namespace SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

/// <summary>Why an image of a content body cannot be shown.</summary>
public enum ContentBlockProblem
{
    /// <summary>The image does not name library media.</summary>
    ExternalImage,

    /// <summary>The image names media that is not in the library.</summary>
    UnknownMedia
}
