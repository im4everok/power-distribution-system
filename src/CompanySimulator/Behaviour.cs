namespace CompanySimulator;

/// <summary>What the company does when an instruction arrives.</summary>
internal enum Behaviour
{
    /// <summary>Reduces the whole amount.</summary>
    Accept,

    /// <summary>Reduces half of the amount.</summary>
    AcceptPart,

    /// <summary>Reduces nothing, and says so.</summary>
    Refuse,

    /// <summary>Reduces the whole amount, but claims 30 MW more than was asked.</summary>
    AcceptTooMuch,

    /// <summary>Answers with an error, and does nothing.</summary>
    Fail,

    /// <summary>Never answers, and does nothing.</summary>
    StaySilent,

    /// <summary>Reduces the whole amount, but never answers.</summary>
    ReduceSilently,
}
