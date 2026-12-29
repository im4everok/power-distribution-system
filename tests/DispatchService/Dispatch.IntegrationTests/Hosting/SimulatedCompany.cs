using System.Diagnostics;
using System.Net.Http.Json;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The company simulator, running in its own process.</summary>
internal sealed class SimulatedCompany : IAsyncDisposable
{
    private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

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

    /// <summary>Chooses what the company does from now on.</summary>
    public Task Behave(string behaviour, CancellationToken cancellationToken) =>
        PutBehaviour(behaviour, cancellationToken);

    /// <summary>Chooses what the company does with the next few calls. After those, it accepts again.</summary>
    public Task Behave(string behaviour, int times, CancellationToken cancellationToken) =>
        PutBehaviour($"{behaviour}?times={times}", cancellationToken);

    /// <summary>Returns what the company received and how much it really reduced, since it was started.</summary>
    public async Task<CompanyReport> GetReport(CancellationToken cancellationToken) =>
        (await Client.GetFromJsonAsync<CompanyReport>("/instructions", cancellationToken))!;

    /// <summary>Waits until the company has received this many instructions, and fails when that takes too long.</summary>
    public Task WaitForInstructions(int count, CancellationToken cancellationToken) =>
        WaitFor(report => report.Received.Count >= count, cancellationToken);

    /// <summary>Waits until the company has reduced this much, and fails when that takes too long.</summary>
    public Task WaitForReduction(decimal reducedMw, CancellationToken cancellationToken) =>
        WaitFor(report => report.ReducedMw >= reducedMw, cancellationToken);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await process.DisposeAsync();
    }

    private async Task WaitFor(Predicate<CompanyReport> isReached, CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();
        CompanyReport report = await GetReport(cancellationToken);

        while (!isReached(report))
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < ReceiveTimeout, $"The company is still at {report}.");
            await Task.Delay(PollInterval, cancellationToken);
            report = await GetReport(cancellationToken);
        }
    }

    private async Task PutBehaviour(string behaviour, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await Client.PutAsync($"/behaviour/{behaviour}", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<bool> IsReady(CancellationToken cancellationToken)
    {
        await GetReport(cancellationToken);
        return true;
    }
}
