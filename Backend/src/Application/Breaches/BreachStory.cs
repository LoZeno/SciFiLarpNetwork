namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>A story active now on the breached network, as a hacker sees it.</summary>
/// <param name="DisplayAuthor">The author's name, as players see it; <see langword="null"/> when it cannot be found.</param>
/// <param name="IsLocked">Whether changing it needs a won challenge first. Reading it never does.</param>
/// <param name="Level">The hacking difficulty.</param>
/// <param name="Version">The version a change must be based on.</param>
/// <param name="IsFlaggedAsFake">Every reader sees it (SPEC-71).</param>
public sealed record BreachStory(
    Guid StoryId,
    string Title,
    string? DisplayAuthor,
    DateTimeOffset StartsAtUtc,
    bool IsLocked,
    int Level,
    long Version,
    bool IsFlaggedAsFake);
