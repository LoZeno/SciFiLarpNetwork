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
    ItemEncrypted,

    /// <summary>The target, a network, opened to a hacker.</summary>
    BreachStarted,

    /// <summary>The hacker's connection to the target, a network, closed.</summary>
    BreachEnded,

    /// <summary>The target, an inbox or a Storage, got a new protection level from a character or a game master.</summary>
    LevelGiven
}
