namespace SciFiLarpNetwork.Common.ContentMarkdown;

/// <summary>The ways the pictures and videos of a content body can break the shared rules.</summary>
public enum ContentBodyProblem
{
    /// <summary>An image points somewhere other than the media library.</summary>
    ExternalImage,

    /// <summary>A picture or video has no text for people who cannot see it.</summary>
    MissingMediaText,

    /// <summary>A <c>media:</c> address has no valid identifier, or an unknown or repeated option.</summary>
    InvalidMediaReference,

    /// <summary>The body places more pictures and videos than its feature allows.</summary>
    TooManyMedia,

    /// <summary>The body names media that is not in the library.</summary>
    UnknownMedia,

    /// <summary>The body gives video options to a picture.</summary>
    OptionsOnPicture
}
