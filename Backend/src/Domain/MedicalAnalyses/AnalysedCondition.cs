namespace SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;

/// <summary>A condition as it was when an analysis started; a later edit never changes the result.</summary>
public sealed record AnalysedCondition(Guid ConditionId, string Name, string Description);
