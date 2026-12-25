namespace SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

/// <param name="Analysis">Set only when <paramref name="Outcome"/> is <see cref="MedicalAnalysisOutcome.Succeeded"/>.</param>
/// <param name="RetryAfter">How long to wait; set only for <see cref="MedicalAnalysisOutcome.TooManyStarts"/>.</param>
public sealed record MedicalAnalysisAnswer(
    MedicalAnalysisOutcome Outcome,
    MedicalAnalysis? Analysis,
    TimeSpan? RetryAfter = null);
