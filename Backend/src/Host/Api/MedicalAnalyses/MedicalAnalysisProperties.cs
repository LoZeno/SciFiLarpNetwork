using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Api.MedicalAnalyses;

/// <param name="SecondsLeft">The rest of the wait by the server's clock; 0 when the analysis is complete.</param>
/// <param name="Finding">What the analysis found; <see langword="null"/> while it runs.</param>
/// <param name="Conditions">The conditions found; <see langword="null"/> while the analysis runs.</param>
public sealed record MedicalAnalysisProperties(
    Guid AnalysisId,
    DateTimeOffset StartedAtUtc,
    int SecondsLeft,
    MedicalAnalysisFinding? Finding,
    IReadOnlyList<AnalysedConditionProperties>? Conditions);
