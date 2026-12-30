namespace SciFiLarpNetwork.Backend.Application.Datapads;

public enum DatapadReaderOutcome
{
    Succeeded,

    /// <summary>No datapad or card has the code, or it is written like neither an access code nor a QR code.</summary>
    CodeNotRecognized,

    /// <summary>The QR code is on a card of something else, such as an item or a character.</summary>
    NotADatapad,

    /// <summary>The character typed too many wrong codes within a minute.</summary>
    TooManyAttempts,

    /// <summary>
    /// The scanned card is deactivated; or the opening is unknown, belongs to another session, or was made with a card
    /// deactivated since or an access code changed since.
    /// </summary>
    NoLongerWorks,

    /// <summary>The opened datapad does not show a file with this identifier, or shows it locked.</summary>
    FileNotFound,

    /// <summary>Players cannot change this datapad (SPEC-66).</summary>
    ReadOnly,

    /// <summary>The datapad itself has a level, so it takes no stolen copies (SPEC-68).</summary>
    Encrypted,

    /// <summary>The datapad already holds as many folders and files as it can.</summary>
    Full,

    /// <summary>The breach the request belongs to ended meanwhile (SPEC-68).</summary>
    BreachEnded,

    /// <summary>The folder or file was changed or deleted since the player read it.</summary>
    ChangedSinceRead,

    /// <summary>The character chose an encryption level above their own, or below the lowest (SPEC-67).</summary>
    LevelNotAllowed,

    /// <summary>The character's encryption game cannot be over yet, or was never started (SPEC-73).</summary>
    EncryptionTooEarly,

    /// <summary>The encryption now takes longer than the game that was started for it (SPEC-73).</summary>
    EncryptionContentGrew,

    /// <summary>The folder still holds folders or files.</summary>
    FolderNotEmpty,

    /// <summary>A change needs a client request id that is not empty.</summary>
    InvalidRequestId,

    /// <summary>The client request id was already used with other content.</summary>
    RequestIdInUse,

    /// <summary>The client closed this request before it arrived.</summary>
    RequestCancelled,

    /// <summary>Other changes kept being saved first; nothing was changed.</summary>
    ConcurrentChange
}
