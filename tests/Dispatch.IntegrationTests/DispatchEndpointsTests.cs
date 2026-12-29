using System.Net;
using System.Text;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class DispatchEndpointsTests(RunningService service)
{
    private readonly string eventId = Guid.NewGuid().ToString();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Receive_ValidRequest_CanBeReadBackWithItsHistory()
    {
        // Arrange
        DateTimeOffset before = DateTimeOffset.UtcNow;

        // Act
        HttpStatusCode answer = await service.Client.SendRequest(eventId, amountMw: 12.345m);
        DispatchAnswer dispatch = await service.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, answer);
        Assert.Equal(eventId, dispatch.EventId);
        Assert.Equal(12.345m, dispatch.AmountMw);
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 17, 0, 0, TimeSpan.Zero), dispatch.StartTimeUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 19, 0, 0, TimeSpan.Zero), dispatch.EndTimeUtc);
        HistoryEntry entry = dispatch.History![0];
        Assert.Null(entry.OldStatus);
        Assert.Equal("Requested", entry.NewStatus);
        Assert.Equal("Grid operator", entry.ChangedBy);
        Assert.Equal("Request received", entry.Reason);
        Assert.InRange(entry.ChangedAtUtc, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Receive_ValidRequest_AnswersWithTheStatusLink()
    {
        // Act
        using HttpResponseMessage response = await Post(
            $$"""
            {"eventId":"{{eventId}}","amountMw":50,"startTimeUtc":"2026-01-15T17:00:00Z",
             "endTimeUtc":"2026-01-15T19:00:00Z"}
            """);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal($"/api/dispatches/{eventId}", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Receive_SameEventIdSeveralTimesAtOnce_AcceptsOnlyOne()
    {
        // Act
        HttpStatusCode[] answers =
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.Client.SendRequest(eventId)));

        // Assert
        Assert.Single(answers, HttpStatusCode.Accepted);
        Assert.Equal(7, answers.Count(answer => answer == HttpStatusCode.Conflict));
        DispatchAnswer dispatch = await service.Client.WaitForStatus(eventId, "Completed");
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
    }

    [Fact]
    public async Task Receive_SavedEventIdWithOtherAmount_IsRefusedAndChangesNothing()
    {
        // Arrange
        await service.Client.SendRequest(eventId, amountMw: 50);
        await service.Client.WaitForStatus(eventId, "Completed");

        // Act
        HttpStatusCode secondAnswer = await service.Client.SendRequest(eventId, amountMw: 70);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, secondAnswer);
        DispatchAnswer dispatch = await service.Client.GetDispatch(eventId);
        Assert.Equal(50, dispatch.AmountMw);
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
    }

    [Fact]
    public async Task Receive_EventIdThatDiffersOnlyInCase_IsTheSameRequest()
    {
        // Arrange
        await service.Client.SendRequest($"a{eventId}", amountMw: 10);
        await service.Client.WaitForStatus($"a{eventId}", "Completed");

        // Act
        HttpStatusCode secondAnswer = await service.Client.SendRequest($"A{eventId}", amountMw: 20);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, secondAnswer);
        Assert.Equal(10, (await service.Client.GetDispatch($"A{eventId}")).AmountMw);
    }

    [Fact]
    public async Task Receive_InvalidFields_Returns400ThatNamesThemAndStartsNothing()
    {
        // Act
        using HttpResponseMessage response = await Post(
            $$"""
            {"eventId":"{{eventId}}","amountMw":0,"startTimeUtc":"2026-01-15T17:00:00Z",
             "endTimeUtc":"2026-01-15T16:00:00Z"}
            """);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(CancellationToken);
        Assert.Contains("amountMw", body, StringComparison.Ordinal);
        Assert.Contains("endTimeUtc", body, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusCode(eventId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"eventId":"evt-1","amountMw":"a lot"}""")]
    [InlineData("""{"eventId":"evt-1","startTimeUtc":"tomorrow"}""")]
    public async Task Receive_UnreadableBody_Returns400(string body)
    {
        // Act
        using HttpResponseMessage response = await Post(body);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownEventId_Returns404()
    {
        // Act
        HttpStatusCode answer = await GetStatusCode(eventId);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, answer);
    }

    [Theory]
    [InlineData("a%0Ab")]
    [InlineData("@a@b")]
    [InlineData("an-id-of-more-than-100-characters-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Get_EventIdThatCannotExist_Returns404(string impossibleId)
    {
        // Act
        HttpStatusCode answer = await GetStatusCode(impossibleId);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, answer);
    }

    private async Task<HttpStatusCode> GetStatusCode(string id)
    {
        using HttpResponseMessage response = await service.Client.GetAsync($"/api/dispatches/{id}", CancellationToken);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> Post(string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        return await service.Client.PostAsync("/api/dispatches", content, CancellationToken);
    }
}
