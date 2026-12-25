namespace SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

/// <summary>
/// The character running analyses. The caller takes both values from the character session, never from the request.
/// </summary>
public sealed record MedicalAnalyst(Guid CharacterSessionId, Guid CharacterId);
