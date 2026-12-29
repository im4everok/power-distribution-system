namespace Dispatch.Application.SendInstruction;

/// <summary>One instruction on its way to a company. It is the same every time that it is sent.</summary>
/// <param name="EventId">The dispatch that the instruction belongs to. The company doesn't see it.</param>
/// <param name="InstructionId">Lets the company recognise an instruction that it already has.</param>
/// <param name="Company">The company that is asked.</param>
/// <param name="AmountMw">How much less power to use, in megawatts.</param>
/// <param name="StartTimeUtc">When the reduction starts.</param>
/// <param name="EndTimeUtc">When the reduction ends.</param>
public sealed record InstructionToSend(
    string EventId,
    Guid InstructionId,
    string Company,
    decimal AmountMw,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc);
