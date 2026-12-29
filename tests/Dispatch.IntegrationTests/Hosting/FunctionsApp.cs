using System.Diagnostics;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The real app, running in its own process through Azure Functions Core Tools.</summary>
internal sealed class FunctionsApp : IAsyncDisposable
{
    private readonly AppProcess process;

    private FunctionsApp(AppProcess process, int port)
    {
        this.process = process;
        Client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
    }

    /// <summary>Calls the app.</summary>
    public HttpClient Client { get; }

    /// <summary>Everything that the app has written to the console so far.</summary>
    public string Output => process.Output;

    /// <summary>Starts the app without waiting for it. The given settings replace those in local.settings.json.</summary>
    public static async Task<FunctionsApp> Launch(
        IReadOnlyDictionary<string, string> settings, CancellationToken cancellationToken)
    {
        await Containers.EnsureRunning(cancellationToken);

        int port = AppProcess.FindFreePort();
        ProcessStartInfo startInfo = CreateStartInfo(port);
        foreach ((string name, string value) in settings)
        {
            startInfo.Environment[name] = value;
        }

        return new FunctionsApp(AppProcess.Start(startInfo), port);
    }

    /// <summary>Starts the app and waits until it accepts requests.</summary>
    public static async Task<FunctionsApp> Start(
        IReadOnlyDictionary<string, string> settings, CancellationToken cancellationToken)
    {
        FunctionsApp app = await Launch(settings, cancellationToken);

        try
        {
            await app.process.WaitUntilReady(() => app.IsReady(cancellationToken), cancellationToken);
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    /// <summary>Starts the app so that it sends its instructions to this company, and waits until it accepts requests.</summary>
    public static Task<FunctionsApp> StartWithCompany(
        string taskHub, Uri companyApiUrl, CancellationToken cancellationToken)
    {
        var settings = new Dictionary<string, string>
        {
            ["TASKHUB_NAME"] = taskHub,
            ["CompanyApiUrl"] = companyApiUrl.ToString(),
        };

        return Start(settings, cancellationToken);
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
    public Task WaitForOutput(string text, CancellationToken cancellationToken) =>
        process.WaitForOutput(text, cancellationToken);

    /// <summary>Waits until the app has stopped by itself, and fails when it keeps running.</summary>
    public Task WaitForExit(CancellationToken cancellationToken) => process.WaitForExit(cancellationToken);

    /// <summary>Stops the app, together with the processes that it started.</summary>
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await process.DisposeAsync();
    }

    private static ProcessStartInfo CreateStartInfo(int port)
    {
        string functionsArguments = $"start --port {port}";

        // npm installs Core Tools on Windows as a .cmd file, which only cmd.exe can start.
        ProcessStartInfo startInfo = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", $"/c func {functionsArguments}")
            : new ProcessStartInfo("func", functionsArguments);

        startInfo.WorkingDirectory = AppProcess.FindBuildFolder("Dispatch.Functions");
        return startInfo;
    }

    private async Task<bool> IsReady(CancellationToken cancellationToken)
    {
        string status = await Client.GetStringAsync("/admin/host/status", cancellationToken);
        return status.Contains("\"Running\"", StringComparison.Ordinal);
    }
}
