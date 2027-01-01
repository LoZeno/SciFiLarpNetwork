using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <summary>Who plays a challenge, as the server knows it from the session of the request.</summary>
/// <param name="CharacterSessionId">The character session, or the hacking session of SPEC-68.</param>
/// <param name="NetworkId">The network of the session, when there is one.</param>
/// <param name="DeviceId">The device of the session, when there is one.</param>
/// <param name="BreachId">The network breach the session is in, when there is one.</param>
public sealed record ChallengeActor(Guid CharacterId, Guid CharacterSessionId, Guid? NetworkId = null, Guid? DeviceId = null,
    Guid? BreachId = null)
{
    /// <summary>The network a character is signed in to; <see langword="null"/> in a hacking session.</summary>
    public Guid? SignedInNetworkId { get; init; }

    /// <summary>The breach that a signed-in character has open through a bridge (SPEC-50).</summary>
    public HackingSession? Remote { get; init; }

    /// <summary>
    /// The same player against a target of this kind: things inside a breached network are played in the remote breach, when
    /// there is one, and everything else in the session of the request.
    /// </summary>
    public ChallengeActor In(HackingTarget target) =>
        target.IsInsideBreach && Remote is { } remote
            ? this with
            {
                CharacterSessionId = remote.SessionId,
                NetworkId = remote.NetworkId,
                BreachId = remote.BreachId
            }
            : this;

    /// <summary>
    /// Whether a target of this kind needs a breach that this player does not have: a signed-in character reaches the things
    /// inside another network only through a remote breach (SPEC-50), which has ended or was never there.
    /// </summary>
    public bool LacksBreachFor(HackingTarget target) =>
        target.IsInsideBreach && SignedInNetworkId is not null && Remote is null;
}
