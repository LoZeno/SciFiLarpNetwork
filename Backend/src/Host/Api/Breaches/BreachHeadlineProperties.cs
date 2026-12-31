namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="DisplayAuthor">Absent when the author cannot be found.</param>
/// <param name="Version">The story's current version, so a client can tell that an open story it shows is old.</param>
public sealed record BreachHeadlineProperties(
    Guid StoryId,
    string Title,
    string? DisplayAuthor,
    DateTimeOffset StartsAtUtc,
    long Version,
    bool IsFlaggedAsFake);
