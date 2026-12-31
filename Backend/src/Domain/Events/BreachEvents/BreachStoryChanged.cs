namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>
/// The hacker changed a news story. The text itself is in the <c>NewsStoryHacked</c> event of the story, saved together with
/// this one.
/// </summary>
/// <param name="PreviousTitle">The headline before the change.</param>
/// <param name="Title">The headline after it.</param>
public sealed record BreachStoryChanged(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    Guid StoryId,
    string PreviousTitle,
    string Title,
    DateTimeOffset OccurredAtUtc);
