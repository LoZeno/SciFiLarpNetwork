using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.NewsFeeds;

/// <param name="DisplayAuthor">Absent when the author cannot be found.</param>
/// <param name="Version">The version shown, which <c>mark-read</c> sends back.</param>
public sealed record NewsFeedStoryProperties(
    Guid StoryId,
    string Title,
    string? DisplayAuthor,
    DateTimeOffset StartsAtUtc,
    bool IsRead,
    long Version,
    bool IsFlaggedAsFake,
    IReadOnlyList<ContentBlockProperties> BodyBlocks);
