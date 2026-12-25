using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses.MedicalAnalysisDocuments;

/// <summary>A character's latest analysis; starting another one replaces it.</summary>
/// <param name="RecentStarts">When the character's latest analyses started, oldest first, for the limit of starts.</param>
public sealed record MedicalAnalysisDocument(
    Guid Id,
    Guid AnalysisId,
    Guid CharacterSessionId,
    MedicalAnalysisFinding Finding,
    IReadOnlyList<AnalysedCondition> Conditions,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset ReadyAtUtc,
    bool IsStopped,
    IReadOnlyList<DateTimeOffset> RecentStarts);
