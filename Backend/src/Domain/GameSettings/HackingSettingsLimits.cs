namespace SciFiLarpNetwork.Backend.Domain.GameSettings;

/// <summary>The limits of each number in <see cref="HackingSettings"/>, under the same name.</summary>
public sealed record HackingSettingsLimits(
    NumberLimits PenaltyCharacterCount,
    NumberLimits MaxKeystrokesPerSecond,
    NumberLimits RequiredHitsBase,
    NumberLimits RequiredHitsPerDifficulty,
    NumberLimits DurationBaseSeconds,
    NumberLimits DurationSecondsPerLevel,
    NumberLimits CooldownSecondsPerDifficulty,
    NumberLimits EncryptionSecondsPerLevel,
    NumberLimits EncryptionGroupPercent,
    NumberLimits LongestEncryptionMinutes,
    NumberLimits EncryptionMinimumItems,
    NumberLimits AlertIntervalMinutes,
    NumberLimits AlertChancePerLevel,
    NumberLimits MinimumPlantingLevel,
    NumberLimits PlantingBonus,
    NumberLimits PlantedStoryHours,
    NumberLimits RemoteDifficultyBonus);
