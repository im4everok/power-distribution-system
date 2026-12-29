using System.Diagnostics;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The real API, running in its own process.</summary>
internal sealed class ApiApp : IAsyncDisposable
{
    private readonly AppProcess process;

    private ApiApp(AppProcess process, Uri url)
    {
        this.process = process;
        Client = new HttpClient { BaseAddress = url };
    }

    /// <summary>Calls the API.</summary>
    public HttpClient Client { get; }

    /// <summary>Everything that the API has written to the console so far.</summary>
    public string Output => process.Output;

    /// <summary>Starts the API without waiting for it. The given settings replace those in its settings file.</summary>
    public static async Task<ApiApp> Launch(
        IReadOnlyDictionary<string, string> settings, CancellationToken cancellationToken)
    {
        await Containers.EnsureRunning(cancellationToken);

        var url = new Uri($"http://127.0.0.1:{AppProcess.FindFreePort()}");
        var startInfo = new ProcessStartInfo("dotnet", $"Dispatch.Api.dll --urls {url}")
        {
            WorkingDirectory = AppProcess.FindBuildFolder("DispatchService/Dispatch.Api"),
        };

        // Only then does it read the settings file that start.ps1 creates.
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        foreach ((string name, string value) in settings)
        {
            startInfo.Environment[name] = value;
        }

        return new ApiApp(AppProcess.Start(startInfo), url);
    }

    /// <summary>Starts the API and waits until it answers.</summary>
    public static async Task<ApiApp> Start(
        IReadOnlyDictionary<string, string> settings, CancellationToken cancellationToken)
    {
        ApiApp api = await Launch(settings, cancellationToken);

        try
        {
            await api.process.WaitUntilReady(() => api.IsReady(cancellationToken), cancellationToken);
            return api;
        }
        catch
        {
            await api.DisposeAsync();
            throw;
        }
    }

    /// <summary>Starts the API with a database address where nothing listens, and waits until it answers.</summary>
    public static Task<ApiApp> StartWithoutDatabase(CancellationToken cancellationToken) =>
        Start(DispatchService.UnreachableDatabase, cancellationToken);

    /// <summary>Waits until the API has written the text to the console, and fails when that takes too long.</summary>
    public Task WaitForOutput(string text, CancellationToken cancellationToken) =>
        process.WaitForOutput(text, cancellationToken);

    /// <summary>Waits until the API has stopped by itself, and fails when it keeps running.</summary>
    public Task WaitForExit(CancellationToken cancellationToken) => process.WaitForExit(cancellationToken);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await process.DisposeAsync();
    }

    // Any answer will do: the health check also answers when the database is down.
    private async Task<bool> IsReady(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await Client.GetAsync("/api/health", cancellationToken);
        return true;
    }
}
