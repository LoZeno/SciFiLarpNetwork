namespace SciFiLarpNetwork.Backend.Domain.CharacterCategories;

public static class TalentLimits
{
    public const int Max = 99;

    public static bool IsValid(int? talentLimit) => talentLimit is null or >= 0 and <= Max;

    /// <summary>The character type's limit when it has one; otherwise the species' limit; otherwise no limit.</summary>
    public static int? Of(int? characterTypeLimit, int? speciesLimit) => characterTypeLimit ?? speciesLimit;
}
