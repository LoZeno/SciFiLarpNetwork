namespace SciFiLarpNetwork.Backend.Domain.HackingPlugs;

/// <summary>What the numbers of a plug may be (SPEC-27). None of them has a maximum.</summary>
public static class PlugRules
{
    public const int MinimumLimitedUses = 2;

    private const int BoostDecimals = 2;

    public static bool IsValidLevel(PlugPower power) =>
        power.Kind == PlugKind.Guarantee ? power.Level >= 1 : power.Level is null;

    public static bool IsValidBoost(PlugPower power) =>
        power.Kind == PlugKind.Boost
            ? power.BoostLevels is { } boost && boost > 0 && decimal.Round(boost, BoostDecimals) == boost
            : power.BoostLevels is null;

    public static bool IsValidCeiling(PlugPower power) =>
        power.Kind == PlugKind.Boost ? power.CeilingDifficulty >= 1 : power.CeilingDifficulty is null;

    /// <param name="previousMode">The mode the plug has now; <see langword="null"/> for a new plug. A plug that takes a
    /// mode starts with its full uses; one that keeps its mode can be given any uses the mode allows.</param>
    public static bool AreValidUses(PlugUsageMode mode, int? remainingUses, PlugUsageMode? previousMode) =>
        mode switch
        {
            PlugUsageMode.SingleUse => remainingUses == 1 || (remainingUses == 0 && previousMode == mode),
            PlugUsageMode.Limited => remainingUses >= (previousMode == mode ? 0 : MinimumLimitedUses),
            _ => remainingUses is null
        };
}
