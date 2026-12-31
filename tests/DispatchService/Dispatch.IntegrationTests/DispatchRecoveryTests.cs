using System.Net;
using Azure.Messaging.ServiceBus;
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
        await using (DispatchService stoppedService =
            await DispatchService.StartWithoutDatabase(TaskHub, CancellationToken))
        {
            Assert.Equal(HttpStatusCode.Accepted, await stoppedService.Client.SendRequest(eventId));
        }

        // Act
        await using DispatchService restartedService = await StartWithDatabase();
        DispatchAnswer dispatch = await restartedService.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
    }

    [Fact]
    public async Task Receive_DatabaseStaysUnreachable_IsReportedAsNotSaved()
    {
        // Arrange
        await using (DispatchService failingService =
            await DispatchService.StartWithoutDatabase(TaskHub, CancellationToken))
        {
            await failingService.Client.SendRequest(eventId);
            await failingService.Workflows.WaitForOutput(
                $"Unexpected error in SaveDispatchActivity for event {eventId}", CancellationToken);
            await failingService.Workflows.WaitForOutput(
                $"Dispatch {eventId} stopped: SaveDispatchActivity failed", CancellationToken);
        }

        // Act
        await using DispatchService workingService = await StartWithDatabase();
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
        await using DispatchService service = await StartWithDatabase();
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
        Dictionary<string, string> settings = DispatchService.CreateSettings(TaskHub, otherService.Company.Url);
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
    public async Task Receive_MessageWhileTheAppIsDown_IsHandledOnceItRuns()
    {
        // Arrange
        await using var queue = new RequestQueue(TaskHub);
        await queue.SendRequest(eventId);

        // Act
        await using DispatchService service = await StartWithDatabase();
        DispatchAnswer dispatch = await service.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Single(dispatch.Instructions!);
    }

    [Fact]
    public async Task Receive_WorkflowEngineIsDownForAMoment_MessageIsHandledInTheSameDelivery()
    {
        // Arrange
        await using var queue = new RequestQueue(TaskHub);
        await using var engineProxy = new WorkflowEngineProxy();
        Dictionary<string, string> settings = DispatchService.CreateSettings(TaskHub, otherService.Company.Url);
        await using ApiApp api = await ApiApp.Start(settings, CancellationToken);
        settings["DURABLE_TASK_SCHEDULER_CONNECTION_STRING"] = engineProxy.ConnectionString;
        await using FunctionsApp workflows = await FunctionsApp.Start(settings, CancellationToken);

        // Act
        engineProxy.Disconnect();
        await queue.SendRequest(eventId);
        await workflows.WaitForOutput($"The message for event {eventId} failed with", CancellationToken);
        engineProxy.Reconnect();

        // Assert
        DispatchAnswer dispatch = await api.Client.WaitForStatus(eventId, "Completed");
        Assert.Single(dispatch.Instructions!);
        Assert.DoesNotContain($"for event {eventId}, delivery 2", workflows.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Receive_WorkflowEngineIsStillDownInTheLastDelivery_MessageIsPutAsideAndReported()
    {
        // Arrange
        await using var queue = new RequestQueue(TaskHub);
        await using var engineProxy = new WorkflowEngineProxy();
        await queue.SendRequest(eventId);
        await using HeldMessage message = await queue.UseUpDeliveries(9);
        Dictionary<string, string> settings = DispatchService.CreateSettings(TaskHub, otherService.Company.Url);
        settings["DURABLE_TASK_SCHEDULER_CONNECTION_STRING"] = engineProxy.ConnectionString;
        await using FunctionsApp workflows = await FunctionsApp.Start(settings, CancellationToken);

        // Act
        engineProxy.Disconnect();
        await message.GiveBack();
        ServiceBusReceivedMessage deadLetter = await queue.TakeDeadLetter(eventId);

        // Assert
        Assert.Equal("MaxDeliveryCountExceeded", deadLetter.DeadLetterReason);
        await workflows.WaitForOutput($"Gave up the message for event {eventId} after 10 deliveries", CancellationToken);
    }

    [Fact]
    public async Task Receive_ServiceBusIsDown_RequestsOverHttpAreStillHandled()
    {
        // Arrange
        Dictionary<string, string> settings = DispatchService.CreateSettings(TaskHub, otherService.Company.Url);
        settings["ServiceBusConnectionString"] =
            "Endpoint=sb://127.0.0.1:1;SharedAccessKeyName=any;SharedAccessKey=any;UseDevelopmentEmulator=true;";
        await using ApiApp api = await ApiApp.Start(settings, CancellationToken);
        await using FunctionsApp workflows = await FunctionsApp.Start(settings, CancellationToken);

        // Act
        await api.Client.SendRequest(eventId);

        // Assert
        await api.Client.WaitForStatus(eventId, "Completed");
    }

    [Fact]
    public async Task Receive_AppCrashesAfterStartingTheWorkflowBeforeFinishingTheMessage_GivesOneDispatch()
    {
        // Arrange
        await using var queue = new RequestQueue(TaskHub);
        await using var engineProxy = new WorkflowEngineProxy();
        Dictionary<string, string> settings = DispatchService.CreateSettings(TaskHub, otherService.Company.Url);
        await using ApiApp api = await ApiApp.Start(settings, CancellationToken);
        settings["DURABLE_TASK_SCHEDULER_CONNECTION_STRING"] = engineProxy.ConnectionString;

        await using (FunctionsApp crashingApp = await FunctionsApp.Start(settings, CancellationToken))
        {
            engineProxy.HoldAnswers();
            await queue.SendRequest(eventId);
            await crashingApp.WaitForOutput($"brings the request for event {eventId}, delivery 1", CancellationToken);
            await api.Client.WaitForStatus(eventId, "Received");
        } // Kills the process while it waits to hear that the workflow was started, so the message isn't finished.

        // Act
        await using FunctionsApp restartedApp =
            await FunctionsApp.Start(DispatchService.CreateSettings(TaskHub, otherService.Company.Url), CancellationToken);
        await restartedApp.WaitForOutput($"brings the request for event {eventId}, delivery 2", CancellationToken);
        await restartedApp.WaitForOutput($"changed nothing: event {eventId} was already received", CancellationToken);

        // Assert
        DispatchAnswer dispatch = await api.Client.WaitForStatus(eventId, "Completed");
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
    }

    [Fact]
    public async Task Dispatch_AppCrashesAfterSendingBeforeSaving_ContinuesByItselfAndReducesOnlyOnce()
    {
        // Arrange
        await using SimulatedCompany company = await SimulatedCompany.Start(CancellationToken);
        await company.Behave("ReduceSilently", times: 1, CancellationToken);

        await using (DispatchService crashingService = await StartWithCompany(company))
        {
            await crashingService.Client.SendRequest(eventId, amountMw: 50);
            await company.WaitForReduction(50, CancellationToken);
        } // Kills the process while it waits for the answer, so nothing can be saved or cleaned up.

        // Act
        await using DispatchService restartedService = await StartWithCompany(company);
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
    public async Task ReceiveOperatorDecision_AppStoppedWhileWaitingForTheOperator_StillEndsTheDispatch()
    {
        // Arrange
        await using SimulatedCompany company = await SimulatedCompany.Start(CancellationToken);
        await company.Behave("AcceptTooMuch", CancellationToken);

        await using (DispatchService stoppedService = await StartWithCompany(company))
        {
            await stoppedService.Client.SendRequest(eventId, amountMw: 50);
            await stoppedService.Workflows.WaitForOutput($"Dispatch {eventId} needs a person", CancellationToken);
        }

        await using DispatchService restartedService = await StartWithCompany(company);
        DispatchAnswer waiting = await restartedService.Client.GetDispatch(eventId);
        var decision = new { outcome = "Accepted", confirmedMw = 50, decidedBy = "Kim", reason = "Confirmed by phone" };

        // Act
        using HttpResponseMessage response =
            await restartedService.Client.SendOperatorDecision(eventId, waiting.Instructions![0].InstructionId, decision);
        DispatchAnswer dispatch = await restartedService.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("InProgress", waiting.Status);
        Assert.Equal(["Sent", "Unknown", "Accepted"], dispatch.Instructions![0].History.Select(entry => entry.NewStatus));
        Assert.Single((await company.GetReport(CancellationToken)).Received);
    }

    private static Task<DispatchService> StartWithCompany(SimulatedCompany company) =>
        DispatchService.StartWithCompany(TaskHub, company.Url, CancellationToken);

    private Task<DispatchService> StartWithDatabase() =>
        StartWithCompany(otherService.Company);
}
