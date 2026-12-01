namespace SciFiLarpNetwork.Backend.Domain.Substances;

/// <summary>
/// Rules for a substance's efficacy and use mode. The description, effect and cost follow the item rules
/// (<see cref="Items.ItemTexts"/>).
/// </summary>
public static class SubstanceTexts
{
    public const int MaximumEfficacy = 999;

    /// <summary>The efficacy is a whole number from 0 to 999.</summary>
    public static bool IsValidEfficacy(int efficacy) => efficacy is >= 0 and <= MaximumEfficacy;

    public static bool IsValidUseMode(SubstanceUseMode useMode) => Enum.IsDefined(useMode);

    public static bool IsValidRole(SubstanceRole role) => Enum.IsDefined(role);
}
