using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <summary>Hacking settings to try out; nothing is saved, so there is no version.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingPreviewRequest(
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
