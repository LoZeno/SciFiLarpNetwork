using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses;

/// <summary>What a sample shows at one moment.</summary>
/// <param name="SampleCode">
/// The code, only when a condition has it: any other text can be a secret, such as the code of an access card typed
/// without its hyphens, so it is never stored.
/// </param>
/// <param name="ScannedCharacterId">The character whose blood sample it is; <see langword="null"/> for any other sample.</param>
internal sealed record ExaminedSample(
    MedicalAnalysisFinding Finding,
    IReadOnlyList<AnalysedCondition> Conditions,
    string? SampleCode = null,
    Guid? ScannedCharacterId = null);
