using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The real app, running in its own process through Azure Functions Core Tools.</summary>
internal sealed class FunctionsApp : IAsyncDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan OutputTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(300);

    private readonly Process process;
    private readonly StringBuilder output = new();

    private FunctionsApp(Process process, int port)
    {
        this.process = process;
        Client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
    }

    /// <summary>Calls the app.</summary>
    public HttpClient Client { get; }

    /// <summary>Everything that the app has written to the console so far.</summary>
    public string Output
    {
        get
        {
            lock (output)
            {
                return output.ToString();
            }
        }
    }

    /// <summary>Starts the app without waiting for it. The given settings replace those in local.settings.json.</summary>
    public static async Task<FunctionsApp> Launch(
        IReadOnlyDictionary<string, string> settings, CancellationToken cancellationToken)
    {
        await Containers.EnsureRunning(cancellationToken);

        int port = FindFreePort();
        ProcessStartInfo startInfo = CreateStartInfo(port);
        foreach ((string name, string value) in settings)
        {
            startInfo.Environment[name] = value;
        }

        var app = new FunctionsApp(new Process { StartInfo = startInfo }, port);
        app.StartProcess();
        return app;
    }

    /// <summary>Starts the app and waits until it accepts requests.</summary>
    public static async Task<FunctionsApp> Start(
        IReadOnlyDictionary<string, string> settings, CancellationToken cancellationToken)
    {
        FunctionsApp app = await Launch(settings, cancellationToken);

        try
        {
            await app.WaitUntilReady(cancellationToken);
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    /// <summary>Starts the app with a database address where nothing listens, and waits until it accepts requests.</summary>
    public static Task<FunctionsApp> StartWithoutDatabase(string taskHub, CancellationToken cancellationToken)
    {
        const string nothingListensHere = "Server=127.0.0.1,1;Database=Dispatch;User ID=sa;Password=wrong;Connect Timeout=3";
        var settings = new Dictionary<string, string>
        {
            ["TASKHUB_NAME"] = taskHub,
            ["SqlConnectionString"] = nothingListensHere,
        };

        return Start(settings, cancellationToken);
    }

    /// <summary>Waits until the app has written the text to the console, and fails when that takes too long.</summary>
    public async Task WaitForOutput(string text, CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();

        while (!Output.Contains(text, StringComparison.Ordinal))
        {
            if (Stopwatch.GetElapsedTime(started) > OutputTimeout)
            {
                throw new TimeoutException($"The app didn't write '{text}' within {OutputTimeout}. Its output:\n{Output}");
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    /// <summary>Waits until the app has stopped by itself, and fails when it keeps running.</summary>
    public async Task WaitForExit(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(StartTimeout);

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The app is still running after {StartTimeout}. Its output:\n{Output}");
        }
    }

    /// <summary>Stops the app, together with the processes that it started.</summary>
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();

        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
        }

        process.Dispose();
    }

    private static ProcessStartInfo CreateStartInfo(int port)
    {
        string functionsArguments = $"start --port {port}";

        // npm installs Core Tools on Windows as a .cmd file, which only cmd.exe can start.
        ProcessStartInfo startInfo = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", $"/c func {functionsArguments}")
            : new ProcessStartInfo("func", functionsArguments);

        startInfo.WorkingDirectory = FindAppFolder();
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        return startInfo;
    }

    private static string FindAppFolder()
    {
        // This assembly runs from tests/<project>/bin/<configuration>/<framework>.
        var framework = new DirectoryInfo(AppContext.BaseDirectory);
        DirectoryInfo configuration = framework.Parent!;
        string repository = Path.GetFullPath(Path.Combine(configuration.FullName, "../../../.."));

        return Path.Combine(repository, "src/Dispatch.Functions/bin", configuration.Name, framework.Name);
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private void StartProcess()
    {
        process.OutputDataReceived += (_, line) => Append(line.Data);
        process.ErrorDataReceived += (_, line) => Append(line.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
    }

    private void Append(string? line)
    {
        lock (output)
        {
            output.AppendLine(line);
        }
    }

    private async Task WaitUntilReady(CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();

        while (!await IsReady(cancellationToken))
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"The app stopped while starting. Its output:\n{Output}");
            }

            if (Stopwatch.GetElapsedTime(started) > StartTimeout)
            {
                throw new TimeoutException($"The app wasn't ready after {StartTimeout}. Its output:\n{Output}");
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private async Task<bool> IsReady(CancellationToken cancellationToken)
    {
        try
        {
            string status = await Client.GetStringAsync("/admin/host/status", cancellationToken);
            return status.Contains("\"Running\"", StringComparison.Ordinal);
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }
}
