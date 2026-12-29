using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>A program that runs in its own process, together with what it writes to the console.</summary>
internal sealed class AppProcess : IAsyncDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan OutputTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(300);

    private readonly Process process;
    private readonly StringBuilder output = new();

    private AppProcess(Process process)
    {
        this.process = process;
    }

    /// <summary>Everything that was written to the console so far.</summary>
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

    /// <summary>Starts the program without waiting until it is ready.</summary>
    public static AppProcess Start(ProcessStartInfo startInfo)
    {
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        var app = new AppProcess(new Process { StartInfo = startInfo });
        app.process.OutputDataReceived += (_, line) => app.Append(line.Data);
        app.process.ErrorDataReceived += (_, line) => app.Append(line.Data);
        app.process.Start();
        app.process.BeginOutputReadLine();
        app.process.BeginErrorReadLine();
        return app;
    }

    /// <summary>Finds the folder with the build output of a project, for the same configuration as the tests.</summary>
    /// <param name="projectFolder">The folder of the project, seen from src/.</param>
    public static string FindBuildFolder(string projectFolder)
    {
        // This assembly runs from tests/<service>/<project>/bin/<configuration>/<framework>.
        var framework = new DirectoryInfo(AppContext.BaseDirectory);
        DirectoryInfo configuration = framework.Parent!;
        string repository = Path.GetFullPath(Path.Combine(configuration.FullName, "../../../../.."));

        return Path.Combine(repository, "src", projectFolder, "bin", configuration.Name, framework.Name);
    }

    /// <summary>Finds a port that nothing uses at the moment.</summary>
    public static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Waits until the check succeeds, and fails when the program stops or when that takes too long.</summary>
    public async Task WaitUntilReady(Func<Task<bool>> isReady, CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();

        while (!await IsReady(isReady))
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

    /// <summary>Waits until the text was written to the console, and fails when that takes too long.</summary>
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

    /// <summary>Waits until the program has stopped by itself, and fails when it keeps running.</summary>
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

    /// <summary>Stops the program, together with the processes that it started.</summary>
    public async ValueTask DisposeAsync()
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
        }

        process.Dispose();
    }

    private static async Task<bool> IsReady(Func<Task<bool>> isReady)
    {
        try
        {
            return await isReady();
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private void Append(string? line)
    {
        lock (output)
        {
            output.AppendLine(line);
        }
    }
}
