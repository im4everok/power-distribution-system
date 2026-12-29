using System.Globalization;
using System.Net;
using System.Text.Json;
using Dispatch.Application.SendInstruction;
using Dispatch.Domain.Dispatches;
using Dispatch.Infrastructure.Companies;

namespace Dispatch.UnitTests.Companies;

public class CompanyClientTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 15, 17, 0, 0, TimeSpan.Zero);

    private readonly InstructionToSend instruction =
        new("evt-1", Guid.NewGuid(), "company-a", 50, Start, Start.AddHours(2));

    [Theory]
    [InlineData("50")]
    [InlineData("12.345")]
    public async Task Send_PossibleAmount_IsAccepted(string acceptedMw)
    {
        // Act
        CompanyAnswer answer = await Send(CreateBody("Accepted", acceptedMw));

        // Assert
        Assert.Equal(InstructionStatus.Accepted, answer.Status);
        Assert.Equal(decimal.Parse(acceptedMw, CultureInfo.InvariantCulture), answer.ConfirmedMw);
        Assert.Equal($"Accepted {acceptedMw} MW", answer.Reason);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("null")]
    public async Task Send_Refusal_IsRejected(string acceptedMw)
    {
        // Act
        CompanyAnswer answer = await Send(CreateBody("Rejected", acceptedMw));

        // Assert
        Assert.Equal(InstructionStatus.Rejected, answer.Status);
        Assert.Equal(0, answer.ConfirmedMw);
    }

    [Theory]
    [InlineData("Accepted", "80", "accepts 80 MW, but 50 MW was asked")]
    [InlineData("Accepted", "0", "accepts 0 MW")]
    [InlineData("Accepted", "-10", "accepts -10 MW")]
    [InlineData("Accepted", "0.0001", "accepts 0.0001 MW")]
    [InlineData("Accepted", "null", "not how much")]
    [InlineData("Rejected", "10", "also accepts an amount")]
    [InlineData("Perhaps", "10", "neither Accepted nor Rejected")]
    public async Task Send_AnswerThatMakesNoSense_IsUnknownAndSaysWhy(string decision, string acceptedMw, string expectedReason)
    {
        // Act
        CompanyAnswer answer = await Send(CreateBody(decision, acceptedMw));

        // Assert
        AssertUnknown(answer, expectedReason);
    }

    [Fact]
    public async Task Send_AnswerAboutAnotherInstruction_IsUnknown()
    {
        // Act
        CompanyAnswer answer =
            await Send($$"""{"instructionId":"{{Guid.NewGuid()}}","decision":"Accepted","acceptedMw":50}""");

        // Assert
        AssertUnknown(answer, "another instruction");
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>Welcome</html>")]
    [InlineData("""{"acceptedMw":"a lot"}""")]
    public async Task Send_UnreadableAnswer_IsUnknown(string body)
    {
        // Act
        CompanyAnswer answer = await Send(body);

        // Assert
        AssertUnknown(answer, "can't be read");
    }

    [Theory]
    [InlineData("null", "empty")]
    [InlineData("{}", "another instruction")]
    public async Task Send_AnswerWithoutContent_IsUnknown(string body, string expectedReason)
    {
        // Act
        CompanyAnswer answer = await Send(body);

        // Assert
        AssertUnknown(answer, expectedReason);
    }

    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout, true)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.NotModified, false)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.NotFound, false)]
    public async Task Send_ErrorStatus_IsUnknownAfterOneAttempt(HttpStatusCode statusCode, bool mayStillAnswer)
    {
        // Arrange
        int attempts = 0;
        using HttpClient http = CreateHttpClient((_, _) =>
        {
            attempts++;
            return Task.FromResult(new HttpResponseMessage(statusCode));
        });

        // Act
        CompanyAnswer answer = await new CompanyClient(http).Send(instruction, TestContext.Current.CancellationToken);

        // Assert
        AssertUnknown(answer, $"HTTP status {(int)statusCode}", mayStillAnswer);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task Send_CompanyUnreachable_IsUnknown()
    {
        // Arrange
        using HttpClient http =
            CreateHttpClient((_, _) => throw new HttpRequestException(HttpRequestError.ConnectionError));

        // Act
        CompanyAnswer answer = await new CompanyClient(http).Send(instruction, TestContext.Current.CancellationToken);

        // Assert
        AssertUnknown(answer, "ConnectionError", mayStillAnswer: true);
    }

    [Fact]
    public async Task Send_AnswerIsTooLarge_IsUnknownForGood()
    {
        // Arrange
        using HttpClient http = CreateHttpClient((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string(' ', 101)) }));
        http.MaxResponseContentBufferSize = 100;

        // Act
        CompanyAnswer answer = await new CompanyClient(http).Send(instruction, TestContext.Current.CancellationToken);

        // Assert
        AssertUnknown(answer, "too large");
    }

    [Fact]
    public async Task Send_NoAnswerInTime_IsUnknown()
    {
        // Arrange
        using HttpClient http = CreateHttpClient(StaySilent);
        http.Timeout = TimeSpan.FromMilliseconds(100);

        // Act
        CompanyAnswer answer = await new CompanyClient(http).Send(instruction, TestContext.Current.CancellationToken);

        // Assert
        AssertUnknown(answer, "No answer within", mayStillAnswer: true);
    }

    [Fact]
    public async Task Send_AppIsStopping_IsNotMistakenForASilentCompany()
    {
        // Arrange
        using HttpClient http = CreateHttpClient(StaySilent);
        using var stopping = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        // Act
        Task Act() => new CompanyClient(http).Send(instruction, stopping.Token);

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(Act);
    }

    [Fact]
    public async Task Send_Always_SendsTheIdAmountAndPeriodToTheCompany()
    {
        // Arrange
        string sentBody = "";
        using HttpClient http = CreateHttpClient(async (request, cancellationToken) =>
        {
            sentBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        // Act
        await new CompanyClient(http).Send(instruction, TestContext.Current.CancellationToken);

        // Assert
        using JsonDocument sent = JsonDocument.Parse(sentBody);
        Assert.Equal(instruction.InstructionId, sent.RootElement.GetProperty("instructionId").GetGuid());
        Assert.Equal(50, sent.RootElement.GetProperty("amountMw").GetDecimal());
        Assert.Equal(Start, sent.RootElement.GetProperty("startTimeUtc").GetDateTimeOffset());
        Assert.Equal(Start.AddHours(2), sent.RootElement.GetProperty("endTimeUtc").GetDateTimeOffset());
    }

    private static void AssertUnknown(CompanyAnswer answer, string expectedReason, bool mayStillAnswer = false)
    {
        Assert.Equal(InstructionStatus.Unknown, answer.Status);
        Assert.Equal(0, answer.ConfirmedMw);
        Assert.Contains(expectedReason, answer.Reason, StringComparison.Ordinal);
        Assert.Equal(mayStillAnswer, answer.MayStillAnswer);
    }

    private static async Task<HttpResponseMessage> StaySilent(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("Not reached.");
    }

    private static HttpClient CreateHttpClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) =>
        new(new FakeCompany(answer)) { BaseAddress = new Uri("http://company.example") };

    private string CreateBody(string decision, string acceptedMw) =>
        $$"""{"instructionId":"{{instruction.InstructionId}}","decision":"{{decision}}","acceptedMw":{{acceptedMw}}}""";

    private async Task<CompanyAnswer> Send(string answerBody)
    {
        using HttpClient http = CreateHttpClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answerBody) }));
        return await new CompanyClient(http).Send(instruction, TestContext.Current.CancellationToken);
    }

    private sealed class FakeCompany(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) => answer(request, cancellationToken);
    }
}
