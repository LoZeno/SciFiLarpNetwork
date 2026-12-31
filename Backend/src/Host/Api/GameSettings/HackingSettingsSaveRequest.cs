using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <param name="Version">The section version the save is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingSettingsSaveRequest(
    [Range(0, long.MaxValue)][property: JsonRequired] long Version,
    [property: JsonRequired] int PenaltyCharacterCount,
    [property: JsonRequired] int MaxKeystrokesPerSecond,
    [property: JsonRequired] int RequiredHitsBase,
    [property: JsonRequired] int RequiredHitsPerDifficulty,
    [property: JsonRequired] int DurationBaseSeconds,
    [property: JsonRequired] int DurationSecondsPerLevel,
    [property: JsonRequired] int CooldownSecondsPerDifficulty,
    [property: JsonRequired] int EncryptionSecondsPerLevel,
    [property: JsonRequired] int EncryptionGroupPercent,
    [property: JsonRequired] bool LimitsEncryptionTime,
    [property: JsonRequired] int LongestEncryptionMinutes,
    [property: JsonRequired] int EncryptionMinimumItems,
    [property: JsonRequired] int AlertIntervalMinutes,
    [property: JsonRequired] int AlertChancePerLevel,
    [property: JsonRequired] int MinimumPlantingLevel,
    [property: JsonRequired] int PlantingBonus,
    [property: JsonRequired] int PlantedStoryHours,
    [property: JsonRequired] int RemoteDifficultyBonus,
    [property: JsonRequired] bool ShowLevelsToHackers)
{
    public HackingSettings ToValues() =>
        new(PenaltyCharacterCount, MaxKeystrokesPerSecond, RequiredHitsBase, RequiredHitsPerDifficulty,
            DurationBaseSeconds, DurationSecondsPerLevel, CooldownSecondsPerDifficulty, EncryptionSecondsPerLevel,
            EncryptionGroupPercent, LimitsEncryptionTime, LongestEncryptionMinutes, EncryptionMinimumItems,
            AlertIntervalMinutes, AlertChancePerLevel, MinimumPlantingLevel, PlantingBonus, PlantedStoryHours,
            RemoteDifficultyBonus, ShowLevelsToHackers);
}
