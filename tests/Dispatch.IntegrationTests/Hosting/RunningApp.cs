namespace Dispatch.IntegrationTests.Hosting;

/// <summary>One app and a company that accepts everything, shared by the tests that don't stop or change them.</summary>
public sealed class RunningApp : IAsyncLifetime
{
    private FunctionsApp? app;
    private SimulatedCompany? company;

    /// <summary>Calls the app.</summary>
    public HttpClient Client => app?.Client ?? throw new InvalidOperationException("The app hasn't started yet.");

    /// <summary>The company that gets the instructions.</summary>
    internal SimulatedCompany Company =>
        company ?? throw new InvalidOperationException("The simulator hasn't started yet.");

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        company = await SimulatedCompany.Start(cancellationToken);
        app = await FunctionsApp.StartWithCompany("tests", company.Url, cancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await app.DisposeAsync();
        }

        if (company is not null)
        {
            await company.DisposeAsync();
        }
    }
}
