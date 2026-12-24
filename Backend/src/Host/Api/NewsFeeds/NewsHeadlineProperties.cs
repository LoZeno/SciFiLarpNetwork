namespace SciFiLarpNetwork.Backend.Api.NewsFeeds;

/// <param name="DisplayAuthor">Absent when the author cannot be found.</param>
public sealed record NewsHeadlineProperties(
    Guid StoryId,
    string Title,
    string? DisplayAuthor,
    DateTimeOffset StartsAtUtc,
    bool IsRead);
