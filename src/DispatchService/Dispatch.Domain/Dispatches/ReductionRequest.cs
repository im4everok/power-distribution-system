using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Dispatch.Domain.Dispatches;

/// <summary>A validated request to use less power for some time.</summary>
/// <param name="EventId">Chosen by the grid operator, and the same when the request is sent again.</param>
/// <param name="AmountMw">How much less power to use, in megawatts.</param>
/// <param name="StartTimeUtc">When the reduction starts.</param>
/// <param name="EndTimeUtc">When the reduction ends.</param>
/// <param name="ReceivedAtUtc">When this system received the request.</param>
public sealed partial record ReductionRequest(
    string EventId,
    decimal AmountMw,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    DateTimeOffset ReceivedAtUtc)
{
    /// <summary>How precise an amount in megawatts can be, because the database keeps no more decimals.</summary>
    public const int MaxAmountDecimals = 3;

    /// <summary>How long it may take at most from the request until a company has its instruction.</summary>
    public static readonly TimeSpan InstructionTimeLimit = TimeSpan.FromSeconds(30);

    /// <summary>Tells whether a request could have this event ID.</summary>
    public static bool IsValidEventId([NotNullWhen(true)] string? eventId) =>
        eventId is not null && EventIdPattern().IsMatch(eventId);

    // The ID is also the workflow's ID and a part of a URL, so only characters that are safe in both are allowed.
    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,100}\z")]
    private static partial Regex EventIdPattern();
}
