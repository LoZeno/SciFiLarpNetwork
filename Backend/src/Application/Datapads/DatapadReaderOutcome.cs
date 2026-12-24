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
    FileNotFound
}
