namespace SciFiLarpNetwork.Common.ContentMarkdown;

/// <param name="Embeds">The body's pictures and videos in document order; empty when <paramref name="Problem"/> is set.</param>
public sealed record ContentBodyMediaScan(IReadOnlyList<ContentMediaEmbed> Embeds, ContentBodyMediaProblem? Problem)
{
    public static ContentBodyMediaScan Failed(ContentBodyMediaProblem problem) => new([], problem);
}
