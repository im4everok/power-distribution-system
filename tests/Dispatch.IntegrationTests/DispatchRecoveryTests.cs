using System.Net;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class DispatchRecoveryTests(RunningApp otherApp)
{
    private const string TaskHub = "tests-recovery";

    private readonly string eventId = Guid.NewGuid().ToString();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Receive_AppStopsBeforeSaving_IsSavedAfterARestart()
    {
        // Arrange
        await using (FunctionsApp stoppedApp = await FunctionsApp.StartWithoutDatabase(TaskHub, CancellationToken))
        {
            Assert.Equal(HttpStatusCode.Accepted, await stoppedApp.Client.SendRequest(eventId));
        }

        // Act
        await using FunctionsApp restartedApp = await StartWithDatabase();
        DispatchAnswer dispatch = await restartedApp.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
    }

    [Fact]
    public async Task Receive_DatabaseStaysUnreachable_IsReportedAsNotSaved()
    {
        // Arrange
        await using (FunctionsApp failingApp = await FunctionsApp.StartWithoutDatabase(TaskHub, CancellationToken))
        {
            await failingApp.Client.SendRequest(eventId);
            await failingApp.WaitForOutput($"Unexpected error in SaveDispatchActivity for event {eventId}", CancellationToken);
            await failingApp.WaitForOutput($"Dispatch {eventId} stopped: SaveDispatchActivity failed", CancellationToken);
        }

        // Act
        await using FunctionsApp workingApp = await StartWithDatabase();
        DispatchAnswer dispatch = await workingApp.Client.GetDispatch(eventId);

        // Assert
        Assert.Equal("NotSaved", dispatch.Status);
        Assert.Contains("new eventId", dispatch.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Receive_DispatchAlreadySavedByAnEarlierRun_ChangesNothingAndContactsNoCompany()
    {
        // Arrange
        await otherApp.Client.SendRequest(eventId, amountMw: 50);
        await otherApp.Client.WaitForStatus(eventId, "Completed");

        // Act: this app has its own task hub, so it doesn't know the ID and runs the save step again.
        await using FunctionsApp app = await StartWithDatabase();
        HttpStatusCode answer = await app.Client.SendRequest(eventId, amountMw: 71.234m);
        await app.WaitForOutput($"Dispatch {eventId} was already saved", CancellationToken);
        await app.WaitForOutput($"Dispatch {eventId} can't go from Completed to InProgress", CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        DispatchAnswer dispatch = await app.Client.GetDispatch(eventId);
        Assert.Equal(50, dispatch.AmountMw);
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
        CompanyReport report = await otherApp.Company.GetReport(CancellationToken);
        Assert.DoesNotContain(report.Received, instruction => instruction.AmountMw == 71.234m);
    }

    [Fact]
    public async Task Dispatch_AppCrashesAfterSendingBeforeSaving_ContinuesByItselfAndReducesOnlyOnce()
    {
        // Arrange
        await using SimulatedCompany company = await SimulatedCompany.Start(CancellationToken);
        await company.Behave("ReduceSilently", times: 1, CancellationToken);

        await using (FunctionsApp crashingApp = await StartWithCompany(company))
        {
            await crashingApp.Client.SendRequest(eventId, amountMw: 50);
            await company.WaitForReduction(50, CancellationToken);
        } // Kills the process while it waits for the answer, so nothing can be saved or cleaned up.

        // Act
        await using FunctionsApp restartedApp = await StartWithCompany(company);
        DispatchAnswer dispatch = await restartedApp.Client.WaitForStatus(eventId, "Completed");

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

        await using (FunctionsApp stoppedApp = await StartWithCompany(company))
        {
            await stoppedApp.Client.SendRequest(eventId, amountMw: 50);
            await stoppedApp.WaitForOutput($"Dispatch {eventId} needs a person", CancellationToken);
        }

        await using FunctionsApp restartedApp = await StartWithCompany(company);
        DispatchAnswer waiting = await restartedApp.Client.GetDispatch(eventId);
        var decision = new { outcome = "Accepted", confirmedMw = 50, decidedBy = "Kim", reason = "Confirmed by phone" };

        // Act
        using HttpResponseMessage response =
            await restartedApp.Client.Settle(eventId, waiting.Instructions![0].InstructionId, decision);
        DispatchAnswer dispatch = await restartedApp.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("InProgress", waiting.Status);
        Assert.Equal(["Sent", "Unknown", "Accepted"], dispatch.Instructions![0].History.Select(entry => entry.NewStatus));
        Assert.Single((await company.GetReport(CancellationToken)).Received);
    }

    private static Task<FunctionsApp> StartWithCompany(SimulatedCompany company) =>
        FunctionsApp.StartWithCompany(TaskHub, company.Url, CancellationToken);

    private Task<FunctionsApp> StartWithDatabase() =>
        StartWithCompany(otherApp.Company);
}
