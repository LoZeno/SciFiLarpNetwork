using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses;

/// <summary>What a sample shows at one moment.</summary>
/// <param name="ScannedCharacterId">The character whose blood sample it is; <see langword="null"/> for any other sample.</param>
internal sealed record ExaminedSample(
    MedicalAnalysisFinding Finding,
    IReadOnlyList<AnalysedCondition> Conditions,
    Guid? ScannedCharacterId = null);
