namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <summary>Who plays a challenge, as the server knows it from the session of the request.</summary>
/// <param name="NetworkId">The network the character is signed in to, when there is one.</param>
/// <param name="DeviceId">The device the character is signed in on, when there is one.</param>
public sealed record ChallengeActor(Guid CharacterId, Guid CharacterSessionId, Guid? NetworkId = null, Guid? DeviceId = null);
