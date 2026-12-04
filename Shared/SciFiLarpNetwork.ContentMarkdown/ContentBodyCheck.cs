namespace SciFiLarpNetwork.Common.ContentMarkdown;

/// <param name="Embeds">The body's pictures and videos in document order; empty when <paramref name="Problem"/> is set.</param>
public sealed record ContentBodyCheck(IReadOnlyList<ContentMediaEmbed> Embeds, ContentBodyProblem? Problem)
{
    /// <summary>The distinct media the body places, in document order.</summary>
    public Guid[] MediaIds => [.. Embeds.Select(embed => embed.MediaId).Distinct()];
}
