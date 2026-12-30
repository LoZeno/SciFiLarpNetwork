namespace SciFiLarpNetwork.Backend.Application.Encryption;

public enum EncryptionOutcome
{
    Succeeded,

    /// <summary>The owner has no such request, or the folder or file to encrypt does not exist.</summary>
    NotFound,

    /// <summary>The character does not have the network, so its Storage there is closed.</summary>
    StorageClosed,

    /// <summary>The character has no open inbox on the network.</summary>
    NoInbox,

    /// <summary>No request has the code a helper entered.</summary>
    UnknownCode,

    /// <summary>
    /// The request expired, was approved, used or cancelled, or was made on another network; the helper is not told which.
    /// </summary>
    NoLongerValid,

    /// <summary>The helper chose a level above their own, or below the lowest.</summary>
    LevelNotAllowed,

    /// <summary>The folder to move something into has a level above the helper's own (SPEC-73).</summary>
    LevelTooLow,

    /// <summary>The helper's game cannot be over yet, or they never opened the request (SPEC-73).</summary>
    TooEarly,

    /// <summary>The folder to move something into already holds that name (SPEC-73).</summary>
    NameUsedInFolder,

    /// <summary>The move gives nothing a higher level, so it needs no encryption (SPEC-73).</summary>
    NotNeeded,

    InvalidRequestId,

    /// <summary>The client request id was already used for another approval.</summary>
    RequestIdInUse,

    /// <summary>The client closed this request id before the approval arrived.</summary>
    RequestCancelled,

    /// <summary>Other changes to the same request kept being saved first.</summary>
    ConcurrentChange
}
