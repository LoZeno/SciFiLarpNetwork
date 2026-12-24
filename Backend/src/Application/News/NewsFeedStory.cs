using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.News;

/// <summary>One active story in full, as a player reads it.</summary>
/// <param name="IsRead">Whether the character has read the story as it is now.</param>
/// <param name="Version">The version shown, which marking the story read names.</param>
public sealed record NewsFeedStory(
    NewsStorySummary Story,
    bool IsRead,
    long Version,
    IReadOnlyList<ContentBlock> BodyBlocks);
