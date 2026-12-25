namespace SciFiLarpNetwork.Backend.Api.MedicalAnalyses;

/// <summary>A condition as players see it, without its identifier.</summary>
public sealed record AnalysedConditionProperties(string Name, string Description);
