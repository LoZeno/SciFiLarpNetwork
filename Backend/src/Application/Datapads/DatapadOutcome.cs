namespace SciFiLarpNetwork.Backend.Application.Datapads;

public enum DatapadOutcome
{
    Succeeded,

    /// <summary>The datapad, or the folder or file of the datapad, does not exist or was removed.</summary>
    NotFound,

    /// <summary>The client must give a new datapad, folder or file an identifier that is not empty.</summary>
    InvalidId,

    InvalidName,
    InvalidDescription,
    InvalidAccessCode,
    InvalidHackingDifficulty,
    NameAlreadyUsed,
    AccessCodeAlreadyUsed,

    /// <summary>The identifier already names a different datapad, folder or file, or another stream.</summary>
    IdInUse,

    InvalidFolderName,
    InvalidFileTitle,
    InvalidBody,
    InvalidEncryptionLevel,

    /// <summary>The chosen folder is not a current folder of the datapad.</summary>
    UnknownFolder,

    /// <summary>Another current folder or file of the same folder has the same name.</summary>
    NameUsedInFolder,

    /// <summary>A folder would be moved into itself or into a folder inside it.</summary>
    MoveIntoItself,

    /// <summary>The datapad would hold more than 200 current folders and files.</summary>
    TooManyItems,

    /// <summary>The folder still holds current folders or files.</summary>
    FolderNotEmpty,

    /// <summary>An image of the body points outside the media library.</summary>
    ExternalImage,

    /// <summary>A picture or video of the body has no text for people who cannot see it.</summary>
    MissingMediaText,

    /// <summary>A <c>media:</c> address of the body is malformed, or has an unknown or repeated option.</summary>
    InvalidMediaReference,

    /// <summary>The body places more than 10 pictures and videos.</summary>
    TooManyMedia,

    /// <summary>The body names media that is not in the library.</summary>
    UnknownMedia,

    /// <summary>The body gives video options to a picture.</summary>
    OptionsOnPicture,

    /// <summary>
    /// A deleted folder or file would come back less protected than it was, and the administrator did not agree to that
    /// level; nothing was restored.
    /// </summary>
    RestoreLowersLevel,

    NoDatapadsSelected,
    InvalidCopyCount,
    TooManyCards,
    UnknownDatapads,
    DatapadArchived,
    InvalidPrintId,
    PrintIdInUse,
    NoCopiesSelected,
    UnknownCopies,
    UnknownProducts,
    ProductAlreadyPrinted,
    ProductCancelled,

    /// <summary>
    /// The edited datapad, folder or file changed since it was read, or another command changed the datapad or media
    /// first; nothing was saved, and saving again re-checks every rule.
    /// </summary>
    ConcurrentChange
}
