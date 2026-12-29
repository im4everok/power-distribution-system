using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class PingWorkflowTests(RunningService service)
{
    private static readonly TimeSpan CompletionTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    [Fact]
    public async Task Start_NewId_RunsToTheEnd()
    {
        // Arrange
        string workflowId = Guid.NewGuid().ToString();

        // Act
        HttpStatusCode startStatus = await StartPing(workflowId);
        PingStatus result = await WaitUntilCompleted(workflowId);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, startStatus);
        Assert.StartsWith("pong ", result.Answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Start_IdOfFinishedWorkflow_IsRefusedAndKeepsTheFirstAnswer()
    {
        // Arrange
        string workflowId = Guid.NewGuid().ToString();
        await StartPing(workflowId);
        PingStatus first = await WaitUntilCompleted(workflowId);

        // Act
        HttpStatusCode secondStart = await StartPing(workflowId);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, secondStart);
        Assert.Equal(first, await GetPing(workflowId));
    }

    [Fact]
    public async Task Start_SameIdSeveralTimesAtOnce_AcceptsOnlyOne()
    {
        // Arrange
        string workflowId = Guid.NewGuid().ToString();

        // Act
        HttpStatusCode[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => StartPing(workflowId)));

        // Assert
        Assert.Single(results, HttpStatusCode.Accepted);
        Assert.Equal(7, results.Count(result => result == HttpStatusCode.Conflict));
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private async Task<HttpStatusCode> StartPing(string workflowId)
    {
        using HttpResponseMessage response =
            await service.Client.PostAsync($"/api/ping/{workflowId}", content: null, CancellationToken);
        return response.StatusCode;
    }

    private async Task<PingStatus> WaitUntilCompleted(string workflowId)
    {
        long started = Stopwatch.GetTimestamp();
        PingStatus? ping = await GetPing(workflowId);

        while (ping?.Status != "Completed")
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < CompletionTimeout, $"The workflow is still {ping?.Status}.");
            await Task.Delay(PollInterval, CancellationToken);
            ping = await GetPing(workflowId);
        }

        return ping;
    }

    private Task<PingStatus?> GetPing(string workflowId) =>
        service.Client.GetFromJsonAsync<PingStatus>($"/api/ping/{workflowId}", CancellationToken);

    private sealed record PingStatus(string Status, string? Answer);
}
