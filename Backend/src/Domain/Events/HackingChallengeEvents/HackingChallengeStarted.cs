using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;

/// <summary>A character started a challenge. Everything it is played by is fixed here, so later changes never reach it.</summary>
/// <param name="CharacterSessionId">The only session that may play it: a character session or a hacking session.</param>
/// <param name="NetworkId">
/// The network that is hacked, or that the target is in; for any other target, the one the character was signed in to.
/// </param>
/// <param name="DeviceId">The device the character was signed in on, when there was one.</param>
/// <param name="TargetName">What game masters know the target by, for the hacking log.</param>
/// <param name="DatapadId">The datapad the target is, or is in, when there is one.</param>
/// <param name="Bonus">What the feature, and a bridge, added to the level of the target.</param>
/// <param name="Difficulty">The level of the target with the bonus.</param>
/// <param name="CharacterLevel">The hacking level, or the cybersecurity level when a hacker is tracked.</param>
/// <param name="EffectiveLevel">The level after the plug.</param>
/// <param name="PlugId">The plug used, when there was one; its code is never stored.</param>
/// <param name="SettingsVersion">The version of the settings copied into <paramref name="Settings"/>.</param>
/// <param name="Characters">What the first key is checked against. Never shown to anybody.</param>
public sealed record HackingChallengeStarted(
    Guid ChallengeId,
    Guid CharacterId,
    Guid CharacterSessionId,
    Guid? NetworkId,
    Guid? DeviceId,
    HackingTarget Target,
    Guid TargetId,
    string TargetName,
    Guid? DatapadId,
    int TargetLevel,
    int Bonus,
    int Difficulty,
    int CharacterLevel,
    decimal EffectiveLevel,
    Guid? PlugId,
    string? PlugName,
    HackingSettings Settings,
    long SettingsVersion,
    ChallengeTerms Terms,
    ChallengeCharacters Characters,
    DateTimeOffset OccurredAtUtc)
{
    /// <summary>The network breach it was started in, when there was one.</summary>
    public Guid? BreachId { get; init; }

    /// <summary>The part of <see cref="Bonus"/> that a bridge added (SPEC-50).</summary>
    public int RemoteBonus { get; init; }

    /// <summary>What a failure makes the character wait for, when that is not the target alone.</summary>
    public Guid? CooldownId { get; init; }
}
