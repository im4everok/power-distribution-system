namespace CompanySimulator;

/// <summary>One large power user. Remembers everything in memory, so a restart makes it forget.</summary>
internal sealed class Company
{
    private const decimal ExcessMw = 30;

    private readonly Lock gate = new();
    private readonly List<Instruction> received = [];
    private readonly Dictionary<Guid, Answer> answers = [];
    private decimal reducedMw;

    /// <summary>What to do with the next new instruction.</summary>
    public Behaviour Behaviour { get; set; }

    /// <summary>Remembers that the instruction arrived.</summary>
    public void Receive(Instruction instruction)
    {
        lock (gate)
        {
            received.Add(instruction);
        }
    }

    /// <summary>Acts on a new instruction. For a known one it does nothing, and gives the same answer as before.</summary>
    public Answer Handle(Instruction instruction)
    {
        lock (gate)
        {
            if (!answers.TryGetValue(instruction.InstructionId, out Answer? answer))
            {
                answer = Act(instruction);
                answers.Add(instruction.InstructionId, answer);
            }

            return answer;
        }
    }

    /// <summary>Shows what was received and reduced so far.</summary>
    public Report CreateReport()
    {
        lock (gate)
        {
            return new Report([.. received], reducedMw);
        }
    }

    private Answer Act(Instruction instruction)
    {
        const int maxDecimals = 3;
        decimal reduction = Behaviour switch
        {
            Behaviour.Refuse => 0,
            Behaviour.AcceptPart => decimal.Round(instruction.AmountMw / 2, maxDecimals),
            _ => instruction.AmountMw,
        };
        reducedMw += reduction;

        decimal claimedMw = Behaviour == Behaviour.AcceptTooMuch ? reduction + ExcessMw : reduction;
        return new Answer(instruction.InstructionId, Behaviour == Behaviour.Refuse ? "Rejected" : "Accepted", claimedMw);
    }
}
