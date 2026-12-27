namespace SciFiLarpNetwork.Backend.Application.CardIdentifications;

public enum CardIdentificationOutcome
{
    Succeeded,
    InvalidRequestId,
    RequestIdInUse,

    /// <summary>No card has the code, or the text is not a code of a card; nothing was started.</summary>
    CodeNotRecognized,

    /// <summary>The card is of something else, such as a datapad or a character; nothing was started.</summary>
    WrongCardKind,

    /// <summary>
    /// The card is of a substance whose role the character cannot read; nothing more may be told. It is told only after
    /// the wait.
    /// </summary>
    NotIdentifiable,

    /// <summary>
    /// The identification was stopped or replaced by another one, belongs to another session, or never existed.
    /// </summary>
    Stopped,

    /// <summary>The character started too many identifications within a minute; nothing was started.</summary>
    TooManyStarts,

    /// <summary>Other starts of the character were saved first, again and again.</summary>
    ConcurrentChange
}
