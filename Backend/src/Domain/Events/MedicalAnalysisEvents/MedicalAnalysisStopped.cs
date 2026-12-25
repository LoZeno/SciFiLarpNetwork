namespace SciFiLarpNetwork.Backend.Domain.Events.MedicalAnalysisEvents;

/// <summary>The character left the screen before the wait ended.</summary>
public sealed record MedicalAnalysisStopped(Guid AnalysisId, Guid CharacterId, DateTimeOffset OccurredAtUtc);
