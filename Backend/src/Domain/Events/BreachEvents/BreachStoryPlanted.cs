namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>
/// The hacker planted a story, which uses up the won challenge. The text itself is in the <c>NewsStoryPlanted</c> event of
/// the story, saved together with this one.
/// </summary>
/// <param name="Title">The headline.</param>
/// <param name="Level">What the challenge was worth when it was won.</param>
/// <param name="ChallengeId">The won challenge.</param>
public sealed record BreachStoryPlanted(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    Guid StoryId,
    string Title,
    int Level,
    Guid ChallengeId,
    DateTimeOffset OccurredAtUtc);
