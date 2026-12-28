namespace SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

public enum PlugCardOutcome
{
    Succeeded,
    NoPlugsSelected,

    /// <summary>The request holds more plugs than one print can hold.</summary>
    TooManyPlugs,

    /// <summary>One or more identifiers match no plug.</summary>
    UnknownPlugs,

    /// <summary>One of the plugs was used, changed or printed meanwhile; nothing was saved.</summary>
    ConcurrentChange,

    /// <summary>The database refused the save, so nothing was saved; the cards printed before still work.</summary>
    NotSaved
}
