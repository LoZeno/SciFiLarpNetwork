namespace SciFiLarpNetwork.Backend.Domain.HackingLog;

/// <summary>What happened, in one entry of the hacking log.</summary>
public enum HackingLogEntryKind
{
    ChallengeStarted,
    ChallengeSucceeded,
    ChallengeFailed,

    /// <summary>The challenge was won, but the target was gone or harder by then, so nothing opened.</summary>
    ChallengeTargetChanged,

    /// <summary>A won challenge opened the target to the character.</summary>
    TargetOpened
}
