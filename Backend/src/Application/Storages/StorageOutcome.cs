namespace SciFiLarpNetwork.Backend.Application.Storages;

public enum StorageOutcome
{
    Succeeded,

    /// <summary>The character does not have the network, so its Storage there is closed.</summary>
    Closed,

    NotFound,
    InvalidRequestId,

    /// <summary>A folder name or file title is not 1–128 characters without control characters.</summary>
    InvalidName,

    InvalidBody,

    /// <summary>A player-written body places a picture or video the file did not already have.</summary>
    MediaNotAllowed,

    /// <summary>A picture or video the body places has no text.</summary>
    MissingMediaText,

    /// <summary>A picture or video the body places has a broken address or unknown video options.</summary>
    InvalidMediaReference,

    /// <summary>The body places more pictures and videos than a file may show.</summary>
    TooManyMedia,

    /// <summary>A picture or video the body places is no longer in the media library.</summary>
    UnknownMedia,

    /// <summary>Autoplay, loop or controls are set on a picture; they are for videos only.</summary>
    OptionsOnPicture,

    /// <summary>Another current folder or file of the same folder has the same name.</summary>
    NameUsedInFolder,

    /// <summary>The folder to place the item in is not a current folder of the Storage.</summary>
    UnknownFolder,

    /// <summary>A folder would be moved into itself or into a folder inside it.</summary>
    MoveIntoItself,

    FolderNotEmpty,

    /// <summary>The Storage already holds its most folders and files.</summary>
    StorageFull,

    /// <summary>The folder or file was changed or removed since it was read.</summary>
    ChangedSinceRead,

    /// <summary>The client request id was already used with different content.</summary>
    RequestIdInUse,

    /// <summary>The client closed this request id before the request arrived.</summary>
    RequestCancelled,

    /// <summary>Other changes to the same Storage kept being saved first.</summary>
    ConcurrentChange,

    /// <summary>The character has no open inbox, so there is no message to save from (WEBFORM-33).</summary>
    NoSenderInbox,

    /// <summary>The opening of the datapad to save from no longer works (WEBFORM-17).</summary>
    DatapadNoLongerWorks,

    /// <summary>The encryption request is not approved now, or was made for something else.</summary>
    EncryptionProofInvalid,

    /// <summary>
    /// The levels the player saw are not the levels now, or, for an encryption, the folder or file changed. Nothing is saved
    /// and an approved encryption request stays usable.
    /// </summary>
    EncryptionLevelsChanged,

    /// <summary>The encryption now takes longer than what was played for, because of added files or changed levels; the approval stays (SPEC-73).</summary>
    EncryptionContentGrew,

    /// <summary>A file would enter an encrypted folder without a game at the folder's level (SPEC-73).</summary>
    EncryptionNeeded,

    /// <summary>The copy would be less protected than its source and the player has not accepted that (SPEC-69).</summary>
    CopyLessProtected
}
