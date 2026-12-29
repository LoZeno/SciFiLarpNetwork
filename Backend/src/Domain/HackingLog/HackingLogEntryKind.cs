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
    TargetOpened,

    /// <summary>A player or a game master deleted the target.</summary>
    ItemDeleted,

    /// <summary>A game master brought the deleted target back.</summary>
    ItemRestored,

    /// <summary>A character gave the target a higher level.</summary>
    ItemEncrypted
}
