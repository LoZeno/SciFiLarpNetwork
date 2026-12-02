using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Management.ViewModels.Media;

/// <summary>The media chosen in the library to place in content, with its text and play settings.</summary>
public sealed record MediaChoice(MediaItem Media, ContentMediaEmbed Embed);
