namespace SciFiLarpNetwork.Backend.Application.Contacts;

public enum ContactOutcome
{
    Succeeded,

    /// <summary>The character has no open inbox on the network.</summary>
    NoInbox,

    NotFound,
    InvalidRequestId,
    InvalidName,
    InvalidAddress,
    InvalidNotes,

    /// <summary>The notes contain a picture or a video.</summary>
    MediaNotAllowed,

    /// <summary>Another contact of the inbox shows this address.</summary>
    AddressAlreadyUsed,

    TooManyContacts,

    /// <summary>The contact was edited or removed since it was read.</summary>
    ChangedSinceRead,

    /// <summary>The client request id was already used with different content.</summary>
    RequestIdInUse,

    /// <summary>The client closed this request id before the request arrived.</summary>
    RequestCancelled,

    /// <summary>Other changes to the same contacts kept being saved first.</summary>
    ConcurrentChange,

    /// <summary>
    /// <b>Add to contacts</b> met a contact added by hand that shows the sender's address; the result names it, so the
    /// player can link it instead.
    /// </summary>
    LinkableContactExists
}
