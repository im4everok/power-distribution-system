using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>Calls the dispatch endpoints as the grid operator would.</summary>
internal static class DispatchClient
{
    private static readonly TimeSpan StatusTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    extension(HttpClient client)
    {
        /// <summary>Sends a valid request, and returns the status code of the answer.</summary>
        public async Task<HttpStatusCode> SendRequest(string eventId, decimal amountMw = 50)
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/dispatches",
                new { eventId, amountMw, startTimeUtc = "2026-01-15T17:00:00Z", endTimeUtc = "2026-01-15T19:00:00Z" },
                CancellationToken);
            return response.StatusCode;
        }

        /// <summary>Sends the operator's decision about an instruction. The caller disposes the answer.</summary>
        public Task<HttpResponseMessage> SendOperatorDecision(string eventId, Guid instructionId, object decision) =>
            client.PostAsJsonAsync(
                $"/api/dispatches/{eventId}/instructions/{instructionId}/decision", decision, CancellationToken);

        /// <summary>Reads a dispatch. Fails when the answer isn't 200.</summary>
        public async Task<DispatchAnswer> GetDispatch(string eventId) =>
            (await client.GetFromJsonAsync<DispatchAnswer>($"/api/dispatches/{eventId}", CancellationToken))!;

        /// <summary>
        /// Reads a dispatch until it has the status, and fails when that takes too long. The service may not know it yet:
        /// a message can still be on its way.
        /// </summary>
        public Task<DispatchAnswer> WaitForStatus(string eventId, string status) =>
            client.WaitFor(eventId, dispatch => dispatch.Status == status);

        /// <summary>Reads a dispatch until its only instruction has the status, and fails when that takes too long.</summary>
        public Task<DispatchAnswer> WaitForInstructionStatus(string eventId, string status) =>
            client.WaitFor(eventId, dispatch => dispatch.Instructions?.SingleOrDefault()?.Status == status);

        private async Task<DispatchAnswer> WaitFor(string eventId, Predicate<DispatchAnswer> isReached)
        {
            long started = Stopwatch.GetTimestamp();
            DispatchAnswer? dispatch = await client.FindDispatch(eventId);

            while (dispatch is null || !isReached(dispatch))
            {
                Assert.True(
                    Stopwatch.GetElapsedTime(started) < StatusTimeout,
                    $"The dispatch is still {dispatch?.ToString() ?? "unknown"}.");
                await Task.Delay(PollInterval, CancellationToken);
                dispatch = await client.FindDispatch(eventId);
            }

            return dispatch;
        }

        private async Task<DispatchAnswer?> FindDispatch(string eventId)
        {
            using HttpResponseMessage response = await client.GetAsync($"/api/dispatches/{eventId}", CancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<DispatchAnswer>(CancellationToken);
        }
    }
}
