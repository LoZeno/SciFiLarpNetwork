namespace SciFiLarpNetwork.Backend.Application.Datapads;

public enum DatapadReaderOutcome
{
    Succeeded,

    /// <summary>No datapad has the access code, or it is not written like one.</summary>
    CodeNotRecognized,

    /// <summary>The character typed too many wrong codes within a minute.</summary>
    TooManyAttempts,

    /// <summary>The opening is unknown, belongs to another session, or its access code is no longer the current one.</summary>
    NoLongerWorks,

    /// <summary>The opened datapad does not show a file with this identifier, or shows it locked.</summary>
    FileNotFound
}
