using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.ReceiveRequest;

/// <summary>What the grid operator sends. Nothing in it can be trusted before <see cref="Validate"/> finds no errors.</summary>
public sealed record RequestInput(string? EventId, decimal? AmountMw, DateTime? StartTimeUtc, DateTime? EndTimeUtc)
{
    private const int MaxAmountMw = 100_000;

    /// <summary>A request without any field.</summary>
    public static RequestInput Empty { get; } = new(null, null, null, null);

    /// <summary>Returns what is wrong, by field name. Empty when the request is valid.</summary>
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (!ReductionRequest.IsValidEventId(EventId))
        {
            errors["eventId"] = ["Required: 1 to 100 letters, digits, hyphens or underscores."];
        }

        if (AmountMw is not (> 0 and <= MaxAmountMw)
            || decimal.Round(AmountMw.Value, ReductionRequest.MaxAmountDecimals) != AmountMw)
        {
            errors["amountMw"] =
            [
                $"Required: above 0, at most {MaxAmountMw}, with at most {ReductionRequest.MaxAmountDecimals} decimals.",
            ];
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

    /// <summary>Converts valid input to the request that the rest of the app works with.</summary>
    public ReductionRequest ToRequest(DateTimeOffset receivedAtUtc) =>
        new(EventId!, AmountMw!.Value, StartTimeUtc!.Value, EndTimeUtc!.Value, receivedAtUtc);
}
