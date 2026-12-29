using System.Net.Http.Json;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class CompanySimulatorTests
{
    private readonly Guid instructionId = Guid.NewGuid();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Instruct_SameInstructionTwice_ReducesOnceAndRepeatsTheAnswer()
    {
        // Arrange
        await using SimulatedCompany company = await SimulatedCompany.Start(CancellationToken);
        await company.Behave("AcceptPart", CancellationToken);
        string firstAnswer = await Instruct(company);
        await company.Behave("Accept", CancellationToken);

        // Act
        string secondAnswer = await Instruct(company);

        // Assert
        Assert.Contains("\"acceptedMw\":25", firstAnswer, StringComparison.Ordinal);
        Assert.Equal(firstAnswer, secondAnswer);
        CompanyReport report = await company.GetReport(CancellationToken);
        Assert.Equal(2, report.Received.Count);
        Assert.Equal(25, report.ReducedMw);
    }

    private async Task<string> Instruct(SimulatedCompany company)
    {
        var instruction = new
        {
            instructionId,
            amountMw = 50,
            startTimeUtc = "2026-01-15T17:00:00Z",
            endTimeUtc = "2026-01-15T19:00:00Z",
        };
        using HttpResponseMessage response =
            await company.Client.PostAsJsonAsync("/instructions", instruction, CancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(CancellationToken);
    }
}
