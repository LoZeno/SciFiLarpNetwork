using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="DisplayAuthor">Absent when the author cannot be found.</param>
/// <param name="IsLocked">Whether changing the story needs a won challenge first.</param>
/// <param name="Level">The level of the lock, only while the game settings show levels to hackers (SPEC-26).</param>
/// <param name="Version">The version a change must be based on.</param>
/// <param name="Body">The Markdown body to edit; absent while the story is locked.</param>
public sealed record BreachStoryProperties(
    Guid StoryId,
    string Title,
    string? DisplayAuthor,
    DateTimeOffset StartsAtUtc,
    bool IsLocked,
    int? Level,
    long Version,
    bool IsFlaggedAsFake,
    IReadOnlyList<ContentBlockProperties> BodyBlocks,
    string? Body,
    int MaximumTitleLength,
    int MaximumBodyLength);
