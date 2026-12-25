using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Domain.Events.MedicalAnalysisEvents;

/// <summary>
/// A character started an analysis, which replaces the one before it. The result and the wait are fixed here, so a change
/// to the condition or to the wait time never reaches a running analysis.
/// </summary>
/// <param name="CharacterSessionId">The only session that may ask for the result.</param>
/// <param name="SampleCode">The code in its stored form; <see langword="null"/> when something else was scanned.</param>
public sealed record MedicalAnalysisStarted(
    Guid AnalysisId,
    Guid CharacterId,
    Guid CharacterSessionId,
    string? SampleCode,
    MedicalAnalysisFinding Finding,
    IReadOnlyList<AnalysedCondition> Conditions,
    int WaitSeconds,
    DateTimeOffset OccurredAtUtc)
{
    /// <summary>The character whose card was scanned as a blood sample, or <see langword="null"/>.</summary>
    public Guid? ScannedCharacterId { get; init; }
}
