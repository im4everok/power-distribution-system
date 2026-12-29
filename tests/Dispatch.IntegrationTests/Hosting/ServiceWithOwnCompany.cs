using System.Diagnostics;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>
/// The service with a company of its own, so that the tests in <see cref="OwnCompanyTests"/> can choose how it behaves.
/// </summary>
public sealed class ServiceWithOwnCompany : IAsyncLifetime
{
    private DistributionService? service;
    private SimulatedCompany? company;

    internal DistributionService Service => service ?? throw new UnreachableException();

    internal SimulatedCompany Company => company ?? throw new UnreachableException();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        company = await SimulatedCompany.Start(cancellationToken);
        service = await DistributionService.StartWithCompany("tests-company", company.Url, cancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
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
