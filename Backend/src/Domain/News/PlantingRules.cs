using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.News;

/// <summary>Rules for the fake stories hackers plant in a breached network (SPEC-56).</summary>
public static class PlantingRules
{
    /// <param name="hackingLevel"><see langword="null"/> for a character without Access Hacking.</param>
    public static bool MayPlant(int? hackingLevel, HackingSettings settings) =>
        hackingLevel >= settings.MinimumPlantingLevel;

    /// <summary>
    /// What planting adds to the network's protection level. The challenge is never easier than 1, so a level 0 network
    /// without a planting bonus still adds 1.
    /// </summary>
    public static int Bonus(int networkLevel, HackingSettings settings) =>
        Math.Max(settings.PlantingBonus, NewsTexts.MinimumHackingDifficulty - networkLevel);

    /// <summary>How hard planting is, and how hard it is for another hacker to change the story afterwards.</summary>
    public static int Difficulty(int networkLevel, HackingSettings settings) =>
        networkLevel + Bonus(networkLevel, settings);

    public static DateTimeOffset EndOf(DateTimeOffset plantedAt, HackingSettings settings) =>
        plantedAt.AddHours(settings.PlantedStoryHours);
}
