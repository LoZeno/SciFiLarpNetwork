using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;

/// <summary>
/// Players upload no media: a body they write may keep the pictures and videos that game masters placed in its saved
/// version, and nothing else.
/// </summary>
internal static class PlayerMediaRule
{
    /// <param name="keptMedia">The media the saved version places; empty for a new body.</param>
    public static bool Allows(string body, IReadOnlyCollection<Guid> keptMedia) =>
        ContentBodyMedia.Images(ContentMarkdown.Parse(body))
            .Select(ContentBodyMedia.MediaId)
            .All(mediaId => mediaId is { } id && keptMedia.Contains(id));
}
