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
        DispatchAnswer dispatch = await restartedApp.Client.WaitForStatus(eventId, "Requested");

        // Assert
        Assert.Single(dispatch.History!);
    }

    [Fact]
    public async Task Receive_DatabaseStaysUnreachable_IsReportedAsNotSaved()
    {
        // Arrange
        await using (FunctionsApp failingApp = await FunctionsApp.StartWithoutDatabase(TaskHub, CancellationToken))
        {
            await failingApp.Client.SendRequest(eventId);
            await failingApp.WaitForOutput($"Unexpected error in SaveDispatchActivity for event {eventId}", CancellationToken);
            await failingApp.WaitForOutput($"Dispatch {eventId} could not be saved", CancellationToken);
        }

        // Act
        await using FunctionsApp workingApp = await StartWithDatabase();
        DispatchAnswer dispatch = await workingApp.Client.GetDispatch(eventId);

        // Assert
        Assert.Equal("NotSaved", dispatch.Status);
        Assert.Contains("new eventId", dispatch.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Receive_DispatchAlreadySavedByAnEarlierRun_SavesNothingTwice()
    {
        // Arrange
        await otherApp.Client.SendRequest(eventId, amountMw: 50);
        await otherApp.Client.WaitForStatus(eventId, "Requested");

        // Act: this app has its own task hub, so it doesn't know the ID and runs the save step again.
        await using FunctionsApp app = await StartWithDatabase();
        HttpStatusCode answer = await app.Client.SendRequest(eventId, amountMw: 70);
        await app.WaitForOutput($"Dispatch {eventId} was already saved", CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        DispatchAnswer dispatch = await app.Client.GetDispatch(eventId);
        Assert.Equal(50, dispatch.AmountMw);
        Assert.Single(dispatch.History!);
    }

    private static Task<FunctionsApp> StartWithDatabase() =>
        FunctionsApp.Start(new Dictionary<string, string> { ["TASKHUB_NAME"] = TaskHub }, CancellationToken);
}
