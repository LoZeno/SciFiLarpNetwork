namespace SciFiLarpNetwork.Backend.Domain.HackingLog;

/// <summary>What happened, in one entry of the hacking log.</summary>
public enum HackingLogEntryKind
{
    ChallengeStarted,
    ChallengeSucceeded,
    ChallengeFailed,

    /// <summary>The challenge was won, but the target was gone or harder by then, so nothing opened.</summary>
    ChallengeTargetChanged,

    /// <summary>The target opened to the character, by a won challenge or without one.</summary>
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
    LevelGiven,

    /// <summary>A hacker copied the target from a breached network to a datapad.</summary>
    ItemCopied,

    /// <summary>A hacker changed the title or body of the target, a news story, from inside a breach.</summary>
    StoryChanged,

    /// <summary>A game master put back the text of the target, a news story, from before hackers changed it.</summary>
    StoryPutBack,

    /// <summary>The character noticed the breach of the target, a hacker.</summary>
    AlertRaised,

    /// <summary>The tracking challenge was won, but a colleague had found the last thing by then.</summary>
    ChallengeNothingLeft,

    /// <summary>The character tracked down that a hacker had done something to the target.</summary>
    HackFound,

    /// <summary>The character tracked down which device the target, a hacker, had used.</summary>
    HackOriginFound,

    /// <summary>A hacker put the target, a fake news story, in a breached network.</summary>
    StoryPlanted,

    /// <summary>The character's check proved the target, a news story, fake, so it is flagged.</summary>
    StoryFlagged,

    /// <summary>The character checked the target, a news story, and found no proof.</summary>
    StoryNotProvenFake,

    /// <summary>A game master took the <b>Flagged as fake</b> mark off the target, a news story.</summary>
    StoryFlagRemoved
}
