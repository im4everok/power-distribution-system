using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.Ping;

/// <summary>The only step of <see cref="PingWorkflow"/>.</summary>
public sealed class PingActivity
{
    /// <summary>Returns a different answer on every run, so that a repeated run can be recognized.</summary>
    [Function(nameof(PingActivity))]
    public static string Run([ActivityTrigger] string? input) => $"pong {Guid.NewGuid()}";
}
