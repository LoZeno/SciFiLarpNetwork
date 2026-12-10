namespace SciFiLarpNetwork.Backend.Domain.Events.SkillEvents;

/// <summary>
/// Appended to a prerequisite-graph stream (one for skills, one for talents) whenever an entry's prerequisites
/// change, so concurrent prerequisite changes conflict on that stream's version and cannot together close a loop.
/// </summary>
public sealed record PrerequisiteGraphChanged(Guid EntryId, DateTimeOffset OccurredAtUtc);
