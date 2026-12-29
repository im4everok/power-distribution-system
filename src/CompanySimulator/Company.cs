namespace CompanySimulator;

/// <summary>One large power user. Remembers everything in memory, so a restart makes it forget.</summary>
internal sealed class Company
{
    private const decimal ExcessMw = 30;

    private readonly Lock gate = new();
    private readonly List<Instruction> received = [];
    private readonly Dictionary<Guid, Answer> answers = [];
    private Behaviour behaviour = Behaviour.Accept;
    private int? remainingTimes;
    private decimal reducedMw;

    /// <summary>Chooses what to do from now on, or only for the next few calls. After those, it accepts again.</summary>
    public void Behave(Behaviour newBehaviour, int? times)
    {
        lock (gate)
        {
            behaviour = newBehaviour;
            remainingTimes = times;
        }
    }

    /// <summary>Remembers that the instruction arrived, and returns what to do with it.</summary>
    public Behaviour Receive(Instruction instruction)
    {
        lock (gate)
        {
            received.Add(instruction);

            if (remainingTimes == 0)
            {
                behaviour = Behaviour.Accept;
                remainingTimes = null;
            }

            remainingTimes--;
            return behaviour;
        }
    }

    /// <summary>Acts on a new instruction. For a known one it does nothing, and gives the same answer as before.</summary>
    public Answer Handle(Instruction instruction, Behaviour how)
    {
        lock (gate)
        {
            if (!answers.TryGetValue(instruction.InstructionId, out Answer? answer))
            {
                answer = Act(instruction, how);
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

    private Answer Act(Instruction instruction, Behaviour how)
    {
        const int maxDecimals = 3;
        decimal reduction = how switch
        {
            Behaviour.Refuse => 0,
            Behaviour.AcceptPart => decimal.Round(instruction.AmountMw / 2, maxDecimals),
            _ => instruction.AmountMw,
        };
        reducedMw += reduction;

        decimal claimedMw = how == Behaviour.AcceptTooMuch ? reduction + ExcessMw : reduction;
        return new Answer(instruction.InstructionId, how == Behaviour.Refuse ? "Rejected" : "Accepted", claimedMw);
    }
}
