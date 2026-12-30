using System.Net;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

[Collection<OwnCompanyTests>]
public class OperatorDecisionTests(ServiceWithOwnCompany setup, RunningService otherService)
{
    private static readonly object AcceptPart =
        new { outcome = "Accepted", confirmedMw = 30, decidedBy = "Kim", reason = "Confirmed by phone" };

    private static readonly object Reject =
        new { outcome = "Rejected", decidedBy = "Kim", reason = "They did nothing" };

    private readonly string eventId = Guid.NewGuid().ToString();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReceiveOperatorDecision_UnknownAsAccepted_EndsTheDispatchAndShowsWhoAndWhy()
    {
        // Arrange
        Guid instructionId = await SendUntilAPersonIsNeeded();
        DateTimeOffset before = DateTimeOffset.UtcNow;

        // Act
        HttpStatusCode answer = await SendOperatorDecision(instructionId, AcceptPart);
        DispatchAnswer dispatch = await setup.Service.Client.WaitForStatus(eventId, "PartiallyCompleted");

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        Assert.Equal(30, dispatch.ConfirmedMw);
        InstructionAnswer instruction = Assert.Single(dispatch.Instructions!);
        Assert.Equal(["Sent", "Unknown", "Accepted"], instruction.History.Select(entry => entry.NewStatus));
        HistoryEntry decision = instruction.History[^1];
        Assert.Equal("Operator Kim", decision.ChangedBy);
        Assert.Equal("Confirmed by phone", decision.Reason);
        Assert.InRange(decision.ChangedAtUtc, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task ReceiveOperatorDecision_UnknownAsRejected_FailsTheDispatch()
    {
        // Arrange
        Guid instructionId = await SendUntilAPersonIsNeeded();

        // Act
        HttpStatusCode answer = await SendOperatorDecision(instructionId, Reject);
        DispatchAnswer dispatch = await setup.Service.Client.WaitForStatus(eventId, "Failed");

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        Assert.Equal(0, dispatch.ConfirmedMw);
        Assert.Equal("Rejected", Assert.Single(dispatch.Instructions!).Status);
    }

    [Fact]
    public async Task ReceiveOperatorDecision_SameDecisionSeveralTimes_CountsOnce()
    {
        // Arrange
        Guid instructionId = await SendUntilAPersonIsNeeded();

        // Act
        HttpStatusCode[] answers = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => SendOperatorDecision(instructionId, AcceptPart)));
        await setup.Service.Client.WaitForStatus(eventId, "PartiallyCompleted");
        HttpStatusCode lateAnswer = await SendOperatorDecision(instructionId, AcceptPart);

        // Assert
        Assert.Contains(HttpStatusCode.Accepted, answers);
        Assert.All(answers, answer => Assert.True(answer is HttpStatusCode.Accepted or HttpStatusCode.Conflict, $"{answer}"));
        Assert.Equal(HttpStatusCode.Conflict, lateAnswer);
        DispatchAnswer dispatch = await setup.Service.Client.GetDispatch(eventId);
        Assert.Equal(30, dispatch.ConfirmedMw);
        Assert.Equal(3, Assert.Single(dispatch.Instructions!).History.Count);
        Assert.Equal(["Requested", "InProgress", "PartiallyCompleted"], dispatch.History!.Select(entry => entry.NewStatus));
    }

    [Fact]
    public async Task ReceiveOperatorDecision_CompanyAlreadyAccepted_Returns409AndChangesNothing()
    {
        // Arrange
        await otherService.Client.SendRequest(eventId, amountMw: 50);
        DispatchAnswer before = await otherService.Client.WaitForStatus(eventId, "Completed");
        Guid instructionId = Assert.Single(before.Instructions!).InstructionId;

        // Act
        using HttpResponseMessage response = await otherService.Client.SendOperatorDecision(eventId, instructionId, Reject);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(CancellationToken);
        Assert.Contains("The instruction is Accepted", body, StringComparison.Ordinal);
        DispatchAnswer after = await otherService.Client.GetDispatch(eventId);
        Assert.Equal("Completed", after.Status);
        Assert.Equal(50, after.ConfirmedMw);
        Assert.Equal(2, Assert.Single(after.Instructions!).History.Count);
    }

    [Fact]
    public async Task ReceiveOperatorDecision_WhileStillResending_IsUsedOnceTheTriesRunOut()
    {
        // Arrange
        await setup.Company.Behave("Fail", CancellationToken);
        await setup.Service.Client.SendRequest(eventId, amountMw: 50);
        DispatchAnswer resending = await setup.Service.Client.WaitForInstructionStatus(eventId, "Unknown");

        // Act
        HttpStatusCode answer = await SendOperatorDecision(resending.Instructions![0].InstructionId, AcceptPart);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        DispatchAnswer dispatch = await setup.Service.Client.WaitForStatus(eventId, "PartiallyCompleted");
        Assert.Equal("Operator Kim", dispatch.Instructions![0].History[^1].ChangedBy);
    }

    [Fact]
    public async Task ReceiveOperatorDecision_CompanyAnswersAfterAll_KeepsTheAnswerOfTheCompany()
    {
        // Arrange
        await setup.Company.Behave("Fail", times: 2, CancellationToken);
        await setup.Service.Client.SendRequest(eventId, amountMw: 50);
        DispatchAnswer resending = await setup.Service.Client.WaitForInstructionStatus(eventId, "Unknown");

        // Act
        HttpStatusCode answer = await SendOperatorDecision(resending.Instructions![0].InstructionId, Reject);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        DispatchAnswer dispatch = await setup.Service.Client.WaitForStatus(eventId, "Completed");
        Assert.Equal(50, dispatch.ConfirmedMw);
        Assert.Equal("company-a", dispatch.Instructions![0].History[^1].ChangedBy);
    }

    [Fact]
    public async Task ReceiveOperatorDecision_InvalidDecision_Returns400ThatNamesTheFieldsAndChangesNothing()
    {
        // Arrange
        Guid instructionId = await SendUntilAPersonIsNeeded();

        // Act
        using HttpResponseMessage response = await setup.Service.Client.SendOperatorDecision(
            eventId, instructionId, new { outcome = "Accepted", confirmedMw = 51 });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(CancellationToken);
        Assert.Contains("confirmedMw", body, StringComparison.Ordinal);
        Assert.Contains("decidedBy", body, StringComparison.Ordinal);
        Assert.Contains("reason", body, StringComparison.Ordinal);
        Assert.Equal("Unknown", (await setup.Service.Client.GetDispatch(eventId)).Instructions![0].Status);
    }

    [Fact]
    public async Task ReceiveOperatorDecision_InstructionOfNoDispatch_Returns404()
    {
        // Act
        HttpStatusCode answer = await SendOperatorDecision(Guid.NewGuid(), Reject);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, answer);
    }

    [Fact]
    public async Task ReceiveOperatorDecision_WorkflowIsGone_Returns409InsteadOfLosingTheDecision()
    {
        // Arrange
        Guid instructionId = await SendUntilAPersonIsNeeded();

        // Act: the other service shares the database, but its workflow engine doesn't know this dispatch.
        using HttpResponseMessage response = await otherService.Client.SendOperatorDecision(eventId, instructionId, AcceptPart);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(CancellationToken);
        Assert.Contains("has stopped", body, StringComparison.Ordinal);
    }

    /// <summary>Uses an answer that makes no sense, because that leads to a person without any resends.</summary>
    private async Task<Guid> SendUntilAPersonIsNeeded()
    {
        await setup.Company.Behave("AcceptTooMuch", CancellationToken);
        await setup.Service.Client.SendRequest(eventId, amountMw: 50);
        await setup.Service.Workflows.WaitForOutput($"Dispatch {eventId} needs a person", CancellationToken);
        return Assert.Single((await setup.Service.Client.GetDispatch(eventId)).Instructions!).InstructionId;
    }

    private async Task<HttpStatusCode> SendOperatorDecision(Guid instructionId, object decision)
    {
        using HttpResponseMessage response = await setup.Service.Client.SendOperatorDecision(eventId, instructionId, decision);
        return response.StatusCode;
    }
}
