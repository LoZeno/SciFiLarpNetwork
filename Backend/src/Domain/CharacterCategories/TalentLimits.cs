namespace SciFiLarpNetwork.Backend.Domain.CharacterCategories;

/// <summary>A character type's talent limit: blank for no limit, or from 0 to <see cref="Max"/>.</summary>
public static class TalentLimits
{
    public const int Max = 99;

    public static bool IsValid(int? talentLimit) => talentLimit is null or >= 0 and <= Max;
}
