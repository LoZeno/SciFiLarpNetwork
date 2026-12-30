using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.GameSettings;

/// <summary>
/// The numbers that <see cref="HackingRules"/> and <see cref="EncryptionEffort"/> work with, and what hackers see of a level
/// (SPEC-26, SPEC-73). Those with a default are missing from settings saved before SPEC-73, except
/// <paramref name="ShowLevelsToHackers"/>, which has one only to stay last: clients show the values in this order.
/// </summary>
/// <param name="EncryptionGroupPercent">The part of the time of its files or messages that a group takes.</param>
/// <param name="LongestEncryptionMinutes">Used only while <paramref name="LimitsEncryptionTime"/> is on.</param>
/// <param name="EncryptionMinimumItems">How many items a whole inbox, Storage or datapad counts as at least.</param>
public sealed record HackingSettings(
    int PenaltyCharacterCount,
    int MaxKeystrokesPerSecond,
    int RequiredHitsBase,
    int RequiredHitsPerDifficulty,
    int DurationBaseSeconds,
    int DurationSecondsPerLevel,
    int CooldownSecondsPerDifficulty,
    int EncryptionSecondsPerLevel,
    int EncryptionGroupPercent = 50,
    bool LimitsEncryptionTime = true,
    int LongestEncryptionMinutes = 15,
    int EncryptionMinimumItems = 10,
    bool ShowLevelsToHackers = false)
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
        EncryptionSecondsPerLevel: 30);

    public static HackingSettingsLimits Limits { get; } = new(
        PenaltyCharacterCount: new(0, HackingRules.Alphabet.Length - 1),
        MaxKeystrokesPerSecond: new(1, 20),
        RequiredHitsBase: new(0, 50),
        RequiredHitsPerDifficulty: new(0, 20),
        DurationBaseSeconds: new(0, 600),
        DurationSecondsPerLevel: new(0, 120),
        CooldownSecondsPerDifficulty: new(0, 900),
        EncryptionSecondsPerLevel: new(0, 300),
        EncryptionGroupPercent: new(1, 99),
        LongestEncryptionMinutes: new(1, 240),
        EncryptionMinimumItems: new(1, 200));

    public bool IsWithinLimits() =>
        Limits.PenaltyCharacterCount.Allow(PenaltyCharacterCount)
        && Limits.MaxKeystrokesPerSecond.Allow(MaxKeystrokesPerSecond)
        && Limits.RequiredHitsBase.Allow(RequiredHitsBase)
        && Limits.RequiredHitsPerDifficulty.Allow(RequiredHitsPerDifficulty)
        && Limits.DurationBaseSeconds.Allow(DurationBaseSeconds)
        && Limits.DurationSecondsPerLevel.Allow(DurationSecondsPerLevel)
        && Limits.CooldownSecondsPerDifficulty.Allow(CooldownSecondsPerDifficulty)
        && Limits.EncryptionSecondsPerLevel.Allow(EncryptionSecondsPerLevel)
        && Limits.EncryptionGroupPercent.Allow(EncryptionGroupPercent)
        && Limits.LongestEncryptionMinutes.Allow(LongestEncryptionMinutes)
        && Limits.EncryptionMinimumItems.Allow(EncryptionMinimumItems);

    /// <summary>
    /// Whether difficulty 1 asks for a hit by the settings themselves, not only by the minimum of
    /// <see cref="HackingRules.RequiredHits"/>.
    /// </summary>
    public bool AskForAHit() => RequiredHitsBase + RequiredHitsPerDifficulty >= 1;

    /// <summary>Whether a level 1 hacker gets enough time to play.</summary>
    public bool GiveLevelOneEnoughTime() =>
        HackingRules.DurationSeconds(this, effectiveLevel: 1) >= MinimumLevelOneDurationSeconds;
}
