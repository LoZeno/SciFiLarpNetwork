namespace SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;

/// <param name="SampleCode">The code in its stored form.</param>
public sealed record ConditionSampleCodeRemoved(Guid ConditionId, string SampleCode, DateTimeOffset OccurredAtUtc);
