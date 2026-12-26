namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <summary>Whether a workbench did what it was asked, or why not. How an attempt ended is not told here.</summary>
public enum WorkbenchAnswerOutcome
{
    Succeeded,
    InvalidRequestId,
    RequestIdInUse,

    /// <summary>The client closed this request id before it arrived.</summary>
    RequestCancelled,

    CodeNotRecognized,
    WrongCardKind,

    /// <summary>The scanned card is deactivated.</summary>
    CardUsedUp,

    CardAlreadyOnBench,

    /// <summary>The mix has no card, or more than any recipe needs.</summary>
    InvalidCardCount,

    /// <summary>Cards of the mix are used up; the answer names them.</summary>
    BenchCardsUsedUp,

    /// <summary>A mix that makes nothing now uses up its cards, and the player was not told; nothing was started.</summary>
    FailureNowUsesUpCards,

    /// <summary>The character started too many attempts within a minute.</summary>
    TooManyStarts,

    /// <summary>The attempt was cancelled, replaced or has expired, belongs to someone else, or never existed.</summary>
    Stopped,

    /// <summary>Other changes were saved first, again and again; nothing was written.</summary>
    ConcurrentChange
}
