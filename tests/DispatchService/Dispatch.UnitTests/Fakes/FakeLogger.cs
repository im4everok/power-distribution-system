using Microsoft.Extensions.Logging;

namespace Dispatch.UnitTests.Fakes;

/// <summary>Remembers what was logged.</summary>
internal sealed class FakeLogger<T> : ILogger<T>
{
    /// <summary>The level and the text of every entry, oldest first.</summary>
    public List<(LogLevel Level, string Text)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Entries.Add((logLevel, formatter(state, exception)));
}
