namespace Dispatch.IntegrationTests.Hosting;

/// <summary>One app with normal settings, shared by the tests that don't stop or break it.</summary>
public sealed class RunningApp : IAsyncLifetime
{
    private FunctionsApp? app;

    /// <summary>Calls the app.</summary>
    public HttpClient Client => app?.Client ?? throw new InvalidOperationException("The app hasn't started yet.");

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        var settings = new Dictionary<string, string> { ["TASKHUB_NAME"] = "tests" };
        app = await FunctionsApp.Start(settings, TestContext.Current.CancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await app.DisposeAsync();
        }
    }
}
