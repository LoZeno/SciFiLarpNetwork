namespace SciFiLarpNetwork.Backend.Api.NewsFeeds;

/// <param name="DisplayAuthor">Absent when the author cannot be found.</param>
/// <param name="Version">The story's current version, so a client can tell that an open story it shows is old. A flag does not change it.</param>
public sealed record NewsHeadlineProperties(
    Guid StoryId,
    string Title,
    string? DisplayAuthor,
    DateTimeOffset StartsAtUtc,
    bool IsRead,
    long Version,
    bool IsFlaggedAsFake);
