using System.Net;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class DispatchRecoveryTests(RunningService otherService)
{
    private const string TaskHub = "tests-recovery";

    private readonly string eventId = Guid.NewGuid().ToString();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Receive_AppStopsBeforeSaving_IsSavedAfterARestart()
    {
        // Arrange
        await using (DistributionService stoppedService =
            await DistributionService.StartWithoutDatabase(TaskHub, CancellationToken))
        {
            Assert.Equal(HttpStatusCode.Accepted, await stoppedService.Client.SendRequest(eventId));
        }

        // Act
        await using DistributionService restartedService = await StartWithDatabase();
        DispatchAnswer dispatch = await restartedService.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
    }

    [Fact]
    public async Task Receive_DatabaseStaysUnreachable_IsReportedAsNotSaved()
    {
        // Arrange
        await using (DistributionService failingService =
            await DistributionService.StartWithoutDatabase(TaskHub, CancellationToken))
        {
            await failingService.Client.SendRequest(eventId);
            await failingService.Workflows.WaitForOutput(
                $"Unexpected error in SaveDispatchActivity for event {eventId}", CancellationToken);
            await failingService.Workflows.WaitForOutput(
                $"Dispatch {eventId} stopped: SaveDispatchActivity failed", CancellationToken);
        }

        // Act
        await using DistributionService workingService = await StartWithDatabase();
        DispatchAnswer dispatch = await workingService.Client.GetDispatch(eventId);

        // Assert
        Assert.Equal("NotSaved", dispatch.Status);
        Assert.Contains("new eventId", dispatch.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Receive_DispatchAlreadySavedByAnEarlierRun_ChangesNothingAndContactsNoCompany()
    {
        // Arrange
        await otherService.Client.SendRequest(eventId, amountMw: 50);
        await otherService.Client.WaitForStatus(eventId, "Completed");

        // Act: this service has its own task hub, so it doesn't know the ID and runs the save step again.
        await using DistributionService service = await StartWithDatabase();
        HttpStatusCode answer = await service.Client.SendRequest(eventId, amountMw: 71.234m);
        await service.Workflows.WaitForOutput($"Dispatch {eventId} was already saved", CancellationToken);
        await service.Workflows.WaitForOutput(
                $"Dispatch {eventId} can't go from Completed to InProgress", CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        DispatchAnswer dispatch = await service.Client.GetDispatch(eventId);
        Assert.Equal(50, dispatch.AmountMw);
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
        CompanyReport report = await otherService.Company.GetReport(CancellationToken);
        Assert.DoesNotContain(report.Received, instruction => instruction.AmountMw == 71.234m);
    }

    [Fact]
    public async Task Receive_WorkflowsAreDown_IsAcceptedAndHandledOnceTheyRun()
    {
        // Arrange
        var settings = new Dictionary<string, string>
        {
            ["TASKHUB_NAME"] = TaskHub,
            ["CompanyApiUrl"] = otherService.Company.Url.ToString(),
        };
        await using ApiApp api = await ApiApp.Start(settings, CancellationToken);

        // Act
        HttpStatusCode answer = await api.Client.SendRequest(eventId);
        DispatchAnswer waiting = await api.Client.GetDispatch(eventId);
        await using FunctionsApp workflows = await FunctionsApp.Start(settings, CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        Assert.Equal("Received", waiting.Status);
        await api.Client.WaitForStatus(eventId, "Completed");
    }

    [Fact]
    public async Task Dispatch_AppCrashesAfterSendingBeforeSaving_ContinuesByItselfAndReducesOnlyOnce()
    {
        // Arrange
        await using SimulatedCompany company = await SimulatedCompany.Start(CancellationToken);
        await company.Behave("ReduceSilently", times: 1, CancellationToken);

        await using (DistributionService crashingService = await StartWithCompany(company))
        {
            await crashingService.Client.SendRequest(eventId, amountMw: 50);
            await company.WaitForReduction(50, CancellationToken);
        } // Kills the process while it waits for the answer, so nothing can be saved or cleaned up.

        // Act
        await using DistributionService restartedService = await StartWithCompany(company);
        DispatchAnswer dispatch = await restartedService.Client.WaitForStatus(eventId, "Completed");

        // Assert
        CompanyReport report = await company.GetReport(CancellationToken);
        Assert.Equal(50, report.ReducedMw);
        Assert.Equal(50, dispatch.ConfirmedMw);
        InstructionAnswer instruction = Assert.Single(dispatch.Instructions!);
        Assert.Equal(
            [instruction.InstructionId, instruction.InstructionId], report.Received.Select(received => received.InstructionId));
        Assert.Equal(["Sent", "Accepted"], instruction.History.Select(entry => entry.NewStatus));
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
    }

    [Fact]
    public async Task Settle_AppStoppedWhileWaitingForTheOperator_StillEndsTheDispatch()
    {
        // Arrange
        await using SimulatedCompany company = await SimulatedCompany.Start(CancellationToken);
        await company.Behave("AcceptTooMuch", CancellationToken);

        await using (DistributionService stoppedService = await StartWithCompany(company))
        {
            await stoppedService.Client.SendRequest(eventId, amountMw: 50);
            await stoppedService.Workflows.WaitForOutput($"Dispatch {eventId} needs a person", CancellationToken);
        }

        await using DistributionService restartedService = await StartWithCompany(company);
        DispatchAnswer waiting = await restartedService.Client.GetDispatch(eventId);
        var decision = new { outcome = "Accepted", confirmedMw = 50, decidedBy = "Kim", reason = "Confirmed by phone" };

        // Act
        using HttpResponseMessage response =
            await restartedService.Client.Settle(eventId, waiting.Instructions![0].InstructionId, decision);
        DispatchAnswer dispatch = await restartedService.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("InProgress", waiting.Status);
        Assert.Equal(["Sent", "Unknown", "Accepted"], dispatch.Instructions![0].History.Select(entry => entry.NewStatus));
        Assert.Single((await company.GetReport(CancellationToken)).Received);
    }

    private static Task<DistributionService> StartWithCompany(SimulatedCompany company) =>
        DistributionService.StartWithCompany(TaskHub, company.Url, CancellationToken);

    private Task<DistributionService> StartWithDatabase() =>
        StartWithCompany(otherService.Company);
}
