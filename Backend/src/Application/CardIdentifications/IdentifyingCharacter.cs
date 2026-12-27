namespace SciFiLarpNetwork.Backend.Application.CardIdentifications;

/// <summary>
/// The character identifying cards. The caller takes both values from the character session, never from the request.
/// </summary>
public sealed record IdentifyingCharacter(Guid CharacterSessionId, Guid CharacterId);
