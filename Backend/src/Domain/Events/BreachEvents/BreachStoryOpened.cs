namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>A won challenge let the hacker change a news story for the rest of the breach (WEBFORM-14).</summary>
/// <param name="Title">The headline at that moment.</param>
/// <param name="Level">The hacking difficulty that was beaten. A story made harder than that is locked again.</param>
public sealed record BreachStoryOpened(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    Guid StoryId,
    string Title,
    int Level,
    Guid ChallengeId,
    DateTimeOffset OccurredAtUtc);
