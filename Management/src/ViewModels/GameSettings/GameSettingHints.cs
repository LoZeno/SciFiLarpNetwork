using System.Collections.Frozen;

namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>The settings whose label alone does not say enough, so the screen explains them.</summary>
internal static class GameSettingHints
{
    private static readonly FrozenSet<string> Explained =
        FrozenSet.Create("encryptionGroupPercent", "limitsEncryptionTime", "longestEncryptionMinutes", "encryptionMinimumItems",
            "alertIntervalMinutes", "alertChancePerLevel", "minimumPlantingLevel", "plantingBonus", "plantedStoryHours",
            "remoteDifficultyBonus");

    /// <returns>The explanation, or <see langword="null"/> for a setting that needs none.</returns>
    public static string? Find(string setting, Func<string, string> translate) =>
        Explained.Contains(setting) ? translate($"gameSettings.{setting}Hint") : null;
}
