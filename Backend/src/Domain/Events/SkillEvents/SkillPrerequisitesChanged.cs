namespace SciFiLarpNetwork.Backend.Domain.Events.SkillEvents;

public sealed record SkillPrerequisitesChanged(Guid SkillId, Guid[][] PrerequisiteGroups, DateTimeOffset OccurredAtUtc); // NOSONAR S2368: Guid[][] is the stored-event and JSON shape of prerequisite groups
