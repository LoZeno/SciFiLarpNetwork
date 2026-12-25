namespace SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

/// <param name="SecondsLeft">The rest of the wait by the server's clock, rounded up; 0 when the analysis is complete.</param>
/// <param name="Result">Set only when the analysis is complete.</param>
public sealed record MedicalAnalysis(
    Guid AnalysisId,
    DateTimeOffset StartedAtUtc,
    int SecondsLeft,
    MedicalAnalysisResult? Result);
