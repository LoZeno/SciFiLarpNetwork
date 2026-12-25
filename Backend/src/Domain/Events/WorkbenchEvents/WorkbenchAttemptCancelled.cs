namespace SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

/// <summary>The player left the bench, or the character started another attempt. Nothing was used up.</summary>
public sealed record WorkbenchAttemptCancelled(Guid AttemptId, Guid CharacterId, DateTimeOffset OccurredAtUtc);
