using System.Diagnostics;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>
/// An app with a company of its own, so that the tests in <see cref="OwnCompanyTests"/> can choose how it behaves.
/// </summary>
public sealed class AppWithOwnCompany : IAsyncLifetime
{
    private FunctionsApp? app;
    private SimulatedCompany? company;

    internal FunctionsApp App => app ?? throw new UnreachableException();

    internal SimulatedCompany Company => company ?? throw new UnreachableException();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        company = await SimulatedCompany.Start(cancellationToken);
        app = await FunctionsApp.StartWithCompany("tests-company", company.Url, cancellationToken);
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
