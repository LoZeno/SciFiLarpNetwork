namespace SciFiLarpNetwork.Common.ContentMarkdown;

/// <summary>A picture or video placed in a content body with <c>![text](media:&lt;id&gt;?options)</c>.</summary>
/// <param name="Text">The text shown to people who cannot see the media.</param>
public sealed record ContentMediaEmbed(Guid MediaId, string Text, ContentVideoOptions Options);
