namespace SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;

/// <summary>
/// A character checked whether a story is fake (SPEC-71). It is not in the story's own stream, because a story must not
/// change when nothing was found.
/// </summary>
/// <param name="ChecksId">The stream, made by <c>FakeNewsRules.ChecksId</c>.</param>
/// <param name="Title">The headline that was checked.</param>
/// <param name="CharacterLevel">The character's cybersecurity level.</param>
/// <param name="IsProvenFake">Whether the check flagged the story, or found it flagged already.</param>
public sealed record NewsStoryChecked(
    Guid ChecksId,
    Guid StoryId,
    Guid NetworkId,
    Guid CharacterId,
    Guid DeviceId,
    string Title,
    int CharacterLevel,
    bool IsProvenFake,
    DateTimeOffset OccurredAtUtc);
