using System.Text.RegularExpressions;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Functions.Dispatches;

/// <summary>What the grid operator sends. Nothing in it can be trusted before <see cref="Validate"/> finds no errors.</summary>
internal sealed partial record DispatchRequestBody(
    string? EventId, decimal? AmountMw, DateTime? StartTimeUtc, DateTime? EndTimeUtc)
{
    /// <summary>How precise an amount in megawatts can be, because the database keeps no more decimals.</summary>
    public const int MaxAmountDecimals = 3;

    private const int MaxAmountMw = 100_000;

    /// <summary>Tells whether a request could have this event ID.</summary>
    public static bool IsValidEventId(string? eventId) => eventId is not null && EventIdPattern().IsMatch(eventId);

    /// <summary>Returns what is wrong, by field name. Empty when the request is valid.</summary>
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (!IsValidEventId(EventId))
        {
            errors["eventId"] = ["Required: 1 to 100 letters, digits, hyphens or underscores."];
        }

        if (AmountMw is not (> 0 and <= MaxAmountMw) || decimal.Round(AmountMw.Value, MaxAmountDecimals) != AmountMw)
        {
            errors["amountMw"] = [$"Required: above 0, at most {MaxAmountMw}, with at most {MaxAmountDecimals} decimals."];
        }

        if (StartTimeUtc is not { Kind: DateTimeKind.Utc })
        {
            errors["startTimeUtc"] = ["Required: a UTC time that ends in Z, such as 2026-01-15T17:00:00Z."];
        }

        if (EndTimeUtc is not { Kind: DateTimeKind.Utc } || EndTimeUtc <= StartTimeUtc)
        {
            errors["endTimeUtc"] = ["Required: a UTC time that ends in Z, later than startTimeUtc."];
        }

        return errors;
    }

    /// <summary>Converts a valid body to the request that the rest of the app works with.</summary>
    public ReductionRequest ToRequest(DateTimeOffset receivedAtUtc) =>
        new(EventId!, AmountMw!.Value, StartTimeUtc!.Value, EndTimeUtc!.Value, receivedAtUtc);

    // The ID is also the workflow's ID and a part of a URL, so only characters that are safe in both are allowed.
    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,100}\z")]
    private static partial Regex EventIdPattern();
}
