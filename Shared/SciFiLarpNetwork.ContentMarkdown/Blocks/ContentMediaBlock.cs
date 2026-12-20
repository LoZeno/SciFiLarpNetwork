namespace SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

/// <summary>A library picture or video.</summary>
/// <param name="Text">The text for people who cannot see the media.</param>
/// <param name="Options">How a video plays; <see cref="ContentVideoOptions.None"/> for a picture.</param>
public sealed record ContentMediaBlock(
    Guid MediaId,
    ContentMediaKind Kind,
    string Text,
    ContentVideoOptions Options,
    int Indent) : ContentBlock(Indent);
