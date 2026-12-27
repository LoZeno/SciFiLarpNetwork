using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.Identifiers;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

/// <summary>Rules of the challenges a character plays (CROSSCUT-03).</summary>
public static class HackingChallengeRules
{
    /// <summary>More keys than any slow connection makes a player wait with, at the highest cap of the settings.</summary>
    public const int MaximumKeysInGroup = 400;

    /// <summary>How long after the end of the time keys still count, so a slow connection costs the player nothing.</summary>
    public static readonly TimeSpan LateKeys = TimeSpan.FromSeconds(10);

    /// <summary>A cooldown this long never ends in practice, and its end is still a valid date.</summary>
    private const long LongestCooldownSeconds = 100L * 365 * 24 * 60 * 60;

    private static readonly Guid StreamNamespace = new("c1a7f0d4-58be-4e0b-9a63-2d7e41b9f385");

    /// <summary>The one stream of a character's challenges, so one runs at a time and its cooldowns are known.</summary>
    public static Guid StreamId(Guid characterId) => NameBasedIds.Create(StreamNamespace, characterId.ToString("D"));

    /// <summary>The flag whose level a challenge against <paramref name="target"/> is played with.</summary>
    public static GameFlag LevelFlag(HackingTarget target) =>
        IsTracking(target) ? GameFlag.ImprovesCybersecurity : GameFlag.ImprovesHacking;

    public static bool IsTracking(HackingTarget target) => target == HackingTarget.TrackedHacker;

    public static int Difficulty(int targetLevel, int bonus) => (int)Math.Min(int.MaxValue, (long)targetLevel + bonus);

    /// <returns>When the character may try the target again; <see langword="null"/> when it may at once.</returns>
    public static DateTimeOffset? CooldownUntil(HackingSettings settings, int difficulty, DateTimeOffset endedAtUtc) =>
        HackingRules.CooldownSeconds(settings, difficulty) is > 0 and var seconds
            ? endedAtUtc.AddSeconds(Math.Min(seconds, LongestCooldownSeconds))
            : null;
}
