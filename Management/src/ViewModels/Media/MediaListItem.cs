namespace SciFiLarpNetwork.Management.ViewModels.Media;

/// <param name="DisplayName">The name, kind, type, and size.</param>
public sealed record MediaListItem(MediaItem Media, string DisplayName);
