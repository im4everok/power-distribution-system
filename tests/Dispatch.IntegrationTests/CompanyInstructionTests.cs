using System.Diagnostics;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class CompanyInstructionTests(CompanyInstructionTests.AppWithOwnCompany setup)
    : IClassFixture<CompanyInstructionTests.AppWithOwnCompany>
{
    private readonly string eventId = Guid.NewGuid().ToString();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Dispatch_CompanyAcceptsEverything_IsCompleted()
    {
        // Arrange
        await setup.Company.Behave("Accept", CancellationToken);
        CompanyReport before = await setup.Company.GetReport(CancellationToken);

        // Act
        await setup.App.Client.SendRequest(eventId, amountMw: 50);
        DispatchAnswer dispatch = await setup.App.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(50, dispatch.AmountMw);
        Assert.Equal(50, dispatch.ConfirmedMw);
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Equal("Confirmed 50 of 50 MW", dispatch.History![^1].Reason);

        InstructionAnswer instruction = Assert.Single(dispatch.Instructions!);
        Assert.Equal("company-a", instruction.Company);
        Assert.Equal(["Sent", "Accepted"], instruction.History.Select(entry => entry.NewStatus));

        CompanyReport after = await setup.Company.GetReport(CancellationToken);
        ReceivedInstruction received = Assert.Single(after.Received.Skip(before.Received.Count));
        Assert.Equal(instruction.InstructionId, received.InstructionId);
        Assert.Equal(50, received.AmountMw);
        Assert.Equal(dispatch.StartTimeUtc, received.StartTimeUtc);
        Assert.Equal(dispatch.EndTimeUtc, received.EndTimeUtc);
        Assert.Equal(before.ReducedMw + 50, after.ReducedMw);
    }

    [Fact]
    public async Task Dispatch_CompanyAcceptsPart_IsPartiallyCompleted()
    {
        // Arrange
        await setup.Company.Behave("AcceptPart", CancellationToken);

        // Act
        await setup.App.Client.SendRequest(eventId, amountMw: 50);
        DispatchAnswer dispatch = await setup.App.Client.WaitForStatus(eventId, "PartiallyCompleted");

        // Assert
        Assert.Equal(50, dispatch.AmountMw);
        Assert.Equal(25, dispatch.ConfirmedMw);
        Assert.Equal("Accepted", Assert.Single(dispatch.Instructions!).Status);
    }

    [Fact]
    public async Task Dispatch_CompanyRefuses_FailsWithoutErrorOrRetry()
    {
        // Arrange
        await setup.Company.Behave("Refuse", CancellationToken);
        int receivedBefore = (await setup.Company.GetReport(CancellationToken)).Received.Count;
        int outputLengthBefore = setup.App.Output.Length;

        // Act
        await setup.App.Client.SendRequest(eventId);
        DispatchAnswer dispatch = await setup.App.Client.WaitForStatus(eventId, "Failed");
        await setup.App.WaitForOutput($"Dispatch {eventId} is Failed", CancellationToken);

        // Assert
        Assert.Equal(0, dispatch.ConfirmedMw);
        Assert.Equal("Rejected", Assert.Single(dispatch.Instructions!).Status);
        Assert.Equal(receivedBefore + 1, (await setup.Company.GetReport(CancellationToken)).Received.Count);
        string output = setup.App.Output[outputLengthBefore..];
        Assert.DoesNotContain("exception", output, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("error", output, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("No usable answer", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("StaySilent", 1, "No answer within 5 seconds")]
    [InlineData("ReduceSilently", 1, "No answer within 5 seconds")]
    [InlineData("Fail", 3, "The company answered with HTTP status 503")]
    public async Task Dispatch_AnswerComesAfterSomeTries_IsCompletedAndReducedOnlyOnce(
        string behaviour, int times, string expectedReason)
    {
        // Arrange
        await setup.Company.Behave(behaviour, times, CancellationToken);
        CompanyReport before = await setup.Company.GetReport(CancellationToken);

        // Act
        await setup.App.Client.SendRequest(eventId, amountMw: 50);
        DispatchAnswer dispatch = await setup.App.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(50, dispatch.ConfirmedMw);
        InstructionAnswer instruction = Assert.Single(dispatch.Instructions!);
        Assert.Equal(["Sent", "Unknown", "Accepted"], instruction.History.Select(entry => entry.NewStatus));
        Assert.Equal(expectedReason, instruction.History[1].Reason);

        CompanyReport after = await setup.Company.GetReport(CancellationToken);
        Assert.Equal(before.ReducedMw + 50, after.ReducedMw);
        ReceivedInstruction[] received = [.. after.Received.Skip(before.Received.Count)];
        Assert.Equal(times + 1, received.Length);
        Assert.All(received, repeat => Assert.Equal(instruction.InstructionId, repeat.InstructionId));
    }

    [Fact]
    public async Task Dispatch_CompanyStaysSilent_StaysOpenAfterFourTriesWithin30Seconds()
    {
        // Arrange
        const int maxTries = 4;
        await setup.Company.Behave("StaySilent", CancellationToken);
        int receivedBefore = (await setup.Company.GetReport(CancellationToken)).Received.Count;
        long started = Stopwatch.GetTimestamp();

        // Act
        await setup.App.Client.SendRequest(eventId, amountMw: 50);
        await setup.Company.WaitForInstructions(receivedBefore + maxTries, CancellationToken);
        TimeSpan timeUntilLastTry = Stopwatch.GetElapsedTime(started);
        await setup.App.WaitForOutput($"Dispatch {eventId} needs a person", CancellationToken);

        // Assert
        Assert.InRange(timeUntilLastTry, TimeSpan.Zero, TimeSpan.FromSeconds(30));
        Assert.Equal(receivedBefore + maxTries, (await setup.Company.GetReport(CancellationToken)).Received.Count);
        DispatchAnswer dispatch = await setup.App.Client.GetDispatch(eventId);
        Assert.Equal("InProgress", dispatch.Status);
        Assert.Equal(0, dispatch.ConfirmedMw);
        InstructionAnswer instruction = Assert.Single(dispatch.Instructions!);
        Assert.Equal(["Sent", "Unknown"], instruction.History.Select(entry => entry.NewStatus));
    }

    [Fact]
    public async Task Dispatch_AnswerMakesNoSense_StaysOpenWithoutAnotherTryAndTheLogSaysWhy()
    {
        // Arrange
        const string expectedReason = "The answer accepts 80 MW, but 50 MW was asked";
        await setup.Company.Behave("AcceptTooMuch", CancellationToken);
        int receivedBefore = (await setup.Company.GetReport(CancellationToken)).Received.Count;

        // Act
        await setup.App.Client.SendRequest(eventId, amountMw: 50);
        await setup.App.WaitForOutput($"Dispatch {eventId} needs a person", CancellationToken);

        // Assert
        DispatchAnswer dispatch = await setup.App.Client.GetDispatch(eventId);
        Assert.Equal("InProgress", dispatch.Status);
        Assert.Equal(0, dispatch.ConfirmedMw);
        InstructionAnswer instruction = Assert.Single(dispatch.Instructions!);
        Assert.Equal("Unknown", instruction.Status);
        Assert.Equal(expectedReason, instruction.History[^1].Reason);
        Assert.Equal(receivedBefore + 1, (await setup.Company.GetReport(CancellationToken)).Received.Count);
        await setup.App.WaitForOutput(
            $"instruction {instruction.InstructionId} for event {eventId}: {expectedReason}", CancellationToken);
    }

    /// <summary>An app with a company of its own, so that these tests can choose how it behaves.</summary>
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
}
