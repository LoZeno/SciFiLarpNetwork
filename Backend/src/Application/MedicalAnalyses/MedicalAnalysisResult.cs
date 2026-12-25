using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

namespace SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

/// <param name="Conditions">Empty unless <paramref name="Finding"/> is <see cref="MedicalAnalysisFinding.Conditions"/>.</param>
public sealed record MedicalAnalysisResult(MedicalAnalysisFinding Finding, IReadOnlyList<AnalysedCondition> Conditions);
