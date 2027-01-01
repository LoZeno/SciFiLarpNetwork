using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;

namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

/// <summary>What game masters read about a challenge in the hacking log, as it was at the start. It holds no code.</summary>
/// <param name="NetworkId">
/// The network that is hacked, or that the target is in; for any other target, the one the character was signed in to.
/// </param>
/// <param name="DeviceId">The device the character was signed in on, when there was one.</param>
/// <param name="TargetName">What game masters know the target by.</param>
/// <param name="DatapadId">The datapad the target is, or is in, when there is one.</param>
/// <param name="StartedAtUtc">When the challenge started; missing in ends recorded before it was kept.</param>
/// <param name="BreachId">The network breach it was started in, when there was one.</param>
public sealed record ChallengeFacts(
    Guid? NetworkId,
    Guid? DeviceId,
    string TargetName,
    Guid? DatapadId,
    int Difficulty,
    int CharacterLevel,
    string? PlugName,
    DateTimeOffset? StartedAtUtc = null,
    Guid? BreachId = null)
{
    public static ChallengeFacts Of(HackingChallengeStarted started) =>
        new(started.NetworkId, started.DeviceId, started.TargetName, started.DatapadId, started.Difficulty,
            started.CharacterLevel, started.PlugName, started.OccurredAtUtc, started.BreachId);
}
