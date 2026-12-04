namespace SciFiLarpNetwork.Backend.Domain.Conditions;

/// <summary>A condition a character has, and when it was assigned.</summary>
public sealed record ConditionAssignment(Guid ConditionId, DateTimeOffset AssignedAtUtc);
