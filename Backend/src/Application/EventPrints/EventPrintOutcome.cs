namespace SciFiLarpNetwork.Backend.Application.EventPrints;

public enum EventPrintOutcome
{
    Succeeded,

    /// <summary>The event does not exist.</summary>
    NotFound,

    /// <summary>The event is Closed, so its print list cannot change.</summary>
    EventClosed,

    /// <summary>The number of copies is not a whole number from 1 to 50.</summary>
    InvalidCopyCount,

    /// <summary>The subject to add does not exist in its catalog.</summary>
    UnknownSubject,

    /// <summary>An archived subject cannot be added.</summary>
    SubjectArchived,

    /// <summary>The subject to remove is not on the print list.</summary>
    NotOnPrintList,

    /// <summary>Other changes to the print list kept winning the race; nothing was saved.</summary>
    ConcurrentChange,

    /// <summary>The print run identifier is empty.</summary>
    InvalidRunId,

    /// <summary>The group has no entry that can print.</summary>
    NothingToPrint,

    /// <summary>The group has no part with this number, or its fingerprint changed since the client read the list.</summary>
    UnknownPart
}
