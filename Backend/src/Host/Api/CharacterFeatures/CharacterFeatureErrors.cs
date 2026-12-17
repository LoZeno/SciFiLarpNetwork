namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

/// <summary>Stable Siren error codes of character features. Each code is also its localization key.</summary>
public static class CharacterFeatureErrors
{
    public const string CharacterSkillRequired = "errors.characterSkillRequired";

    public static ApiException SkillRequired() =>
        new(StatusCodes.Status403Forbidden, CharacterSkillRequired, CharacterSkillRequired);
}
