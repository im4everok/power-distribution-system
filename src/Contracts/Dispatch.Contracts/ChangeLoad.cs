namespace Dispatch.Contracts;

/// <summary>Asks DispatchService to reduce the load. It may arrive more than once.</summary>
/// <param name="EventId">Identifies the request. The same ID is only handled once.</param>
/// <param name="AmountMw">How much less power has to be used.</param>
/// <param name="StartTimeUtc">When the reduction starts, in UTC.</param>
/// <param name="EndTimeUtc">When the reduction ends, in UTC.</param>
public sealed record ChangeLoad(string EventId, decimal AmountMw, DateTime StartTimeUtc, DateTime EndTimeUtc);
