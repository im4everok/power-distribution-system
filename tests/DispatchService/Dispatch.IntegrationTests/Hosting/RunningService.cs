namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The service and a company that accepts everything, shared by the tests that don't stop or change them.</summary>
public sealed class RunningService : IAsyncLifetime
{
    private const string TaskHub = "tests";

    private DispatchService? service;
    private SimulatedCompany? company;

    /// <summary>Calls the API.</summary>
    public HttpClient Client => service?.Client ?? throw new InvalidOperationException("The service hasn't started yet.");

    /// <summary>The app that runs the workflows and receives the messages.</summary>
    internal FunctionsApp Workflows =>
        service?.Workflows ?? throw new InvalidOperationException("The service hasn't started yet.");

    /// <summary>Brings requests to the service as messages.</summary>
    internal RequestQueue Queue { get; } = new(TaskHub);

    /// <summary>The company that gets the instructions.</summary>
    internal SimulatedCompany Company =>
        company ?? throw new InvalidOperationException("The simulator hasn't started yet.");

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        company = await SimulatedCompany.Start(cancellationToken);
        service = await DispatchService.StartWithCompany(TaskHub, company.Url, cancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await Queue.DisposeAsync();

        if (service is not null)
        {
            await service.DisposeAsync();
        }

        if (company is not null)
        {
            await company.DisposeAsync();
        }
    }
}
