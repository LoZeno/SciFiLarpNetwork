using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.GameSettings;

/// <summary>The numbers that <see cref="HackingRules"/> works with, and what hackers see of a level (SPEC-26).</summary>
public sealed record HackingSettings(
    int PenaltyCharacterCount,
    int MaxKeystrokesPerSecond,
    int RequiredHitsBase,
    int RequiredHitsPerDifficulty,
    int DurationBaseSeconds,
    int DurationSecondsPerLevel,
    int CooldownSecondsPerDifficulty,
    int EncryptionSecondsPerLevel,
    bool ShowLevelsToHackers)
{
    public const int MinimumLevelOneDurationSeconds = 10;

    /// <summary>In force until an administrator saves other settings.</summary>
    public static HackingSettings Default { get; } = new(
        PenaltyCharacterCount: 0,
        MaxKeystrokesPerSecond: 3,
        RequiredHitsBase: 4,
        RequiredHitsPerDifficulty: 1,
        DurationBaseSeconds: 44,
        DurationSecondsPerLevel: 12,
        CooldownSecondsPerDifficulty: 120,
        EncryptionSecondsPerLevel: 30,
        ShowLevelsToHackers: false);

    public static HackingSettingsLimits Limits { get; } = new(
        PenaltyCharacterCount: new(0, HackingRules.Alphabet.Length - 1),
        MaxKeystrokesPerSecond: new(1, 20),
        RequiredHitsBase: new(0, 50),
        RequiredHitsPerDifficulty: new(0, 20),
        DurationBaseSeconds: new(0, 600),
        DurationSecondsPerLevel: new(0, 120),
        CooldownSecondsPerDifficulty: new(0, 900),
        EncryptionSecondsPerLevel: new(0, 300));

    public bool IsWithinLimits() =>
        Limits.PenaltyCharacterCount.Allow(PenaltyCharacterCount)
        && Limits.MaxKeystrokesPerSecond.Allow(MaxKeystrokesPerSecond)
        && Limits.RequiredHitsBase.Allow(RequiredHitsBase)
        && Limits.RequiredHitsPerDifficulty.Allow(RequiredHitsPerDifficulty)
        && Limits.DurationBaseSeconds.Allow(DurationBaseSeconds)
        && Limits.DurationSecondsPerLevel.Allow(DurationSecondsPerLevel)
        && Limits.CooldownSecondsPerDifficulty.Allow(CooldownSecondsPerDifficulty)
        && Limits.EncryptionSecondsPerLevel.Allow(EncryptionSecondsPerLevel);

    /// <summary>
    /// Whether difficulty 1 asks for a hit by the settings themselves, not only by the minimum of
    /// <see cref="HackingRules.RequiredHits"/>.
    /// </summary>
    public bool AskForAHit() => RequiredHitsBase + RequiredHitsPerDifficulty >= 1;

    /// <summary>Whether a level 1 hacker gets enough time to play.</summary>
    public bool GiveLevelOneEnoughTime() =>
        HackingRules.DurationSeconds(this, effectiveLevel: 1) >= MinimumLevelOneDurationSeconds;
}
