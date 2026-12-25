namespace SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;

/// <param name="SampleCode">The code in its stored form.</param>
public sealed record ConditionSampleCodeAdded(Guid ConditionId, string SampleCode, DateTimeOffset OccurredAtUtc);
