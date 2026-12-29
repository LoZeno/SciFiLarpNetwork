namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <summary>Who plays a challenge, as the server knows it from the session of the request.</summary>
/// <param name="CharacterSessionId">The character session, or the hacking session of SPEC-68.</param>
/// <param name="NetworkId">The network of the session, when there is one.</param>
/// <param name="DeviceId">The device of the session, when there is one.</param>
/// <param name="BreachId">The network breach the session is in, when there is one.</param>
public sealed record ChallengeActor(Guid CharacterId, Guid CharacterSessionId, Guid? NetworkId = null, Guid? DeviceId = null,
    Guid? BreachId = null);
