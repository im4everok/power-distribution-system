using System.Diagnostics;
using System.Net.Http.Json;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The company simulator, running in its own process.</summary>
internal sealed class SimulatedCompany : IAsyncDisposable
{
    private readonly AppProcess process;

    private SimulatedCompany(AppProcess process, Uri url)
    {
        this.process = process;
        Url = url;
        Client = new HttpClient { BaseAddress = url };
    }

    /// <summary>The address where the company can be reached.</summary>
    public Uri Url { get; }

    /// <summary>Calls the simulator.</summary>
    public HttpClient Client { get; }

    /// <summary>Starts the simulator and waits until it answers. It accepts everything until told otherwise.</summary>
    public static async Task<SimulatedCompany> Start(CancellationToken cancellationToken)
    {
        var url = new Uri($"http://127.0.0.1:{AppProcess.FindFreePort()}");
        var startInfo = new ProcessStartInfo("dotnet", $"CompanySimulator.dll --urls {url}")
        {
            WorkingDirectory = AppProcess.FindBuildFolder("CompanySimulator"),
        };
        var company = new SimulatedCompany(AppProcess.Start(startInfo), url);

        try
        {
            await company.process.WaitUntilReady(() => company.IsReady(cancellationToken), cancellationToken);
            return company;
        }
        catch
        {
            await company.DisposeAsync();
            throw;
        }
    }

    /// <summary>Chooses what the company does with new instructions.</summary>
    public async Task Behave(string behaviour, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await Client.PutAsync($"/behaviour/{behaviour}", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Returns what the company received and how much it really reduced, since it was started.</summary>
    public async Task<CompanyReport> GetReport(CancellationToken cancellationToken) =>
        (await Client.GetFromJsonAsync<CompanyReport>("/instructions", cancellationToken))!;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await process.DisposeAsync();
    }

    private async Task<bool> IsReady(CancellationToken cancellationToken)
    {
        await GetReport(cancellationToken);
        return true;
    }
}
