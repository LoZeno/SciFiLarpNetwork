namespace SciFiLarpNetwork.Backend.Application.AccessCards;

public enum AccessCardOutcome
{
    Succeeded,
    EventNotFound,
    NoCharactersSelected,

    /// <summary>The request holds more characters than one print can hold.</summary>
    TooManyCharacters,

    /// <summary>One or more identifiers match no character.</summary>
    UnknownCharacters,

    /// <summary>A character is not registered for any day of the event.</summary>
    NotRegistered,

    /// <summary>Another print replaced the code of one of the characters first; nothing was saved.</summary>
    ConcurrentChange,

    /// <summary>The database refused the new codes; nothing was saved and the printed cards keep working.</summary>
    NotSaved
}
