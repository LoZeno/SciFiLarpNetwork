using SciFiLarpNetwork.Backend.Application.Skills;

namespace SciFiLarpNetwork.Backend.Api.Skills;

/// <summary>
/// Maps catalog command outcomes to stable Siren error codes. Each code is also its localization key.
/// </summary>
public static class CatalogErrors
{
    public const string StaleVersion = "errors.staleVersion";
    public const string NameAlreadyUsed = "errors.nameAlreadyUsed";
    public const string InvalidName = "errors.invalidName";
    public const string InvalidDescription = "errors.invalidDescription";
    public const string InvalidCost = "errors.invalidCost";
    public const string UnknownTalent = "errors.unknownTalent";
    public const string TalentArchived = "errors.talentArchived";
    public const string UnknownCardFlag = "errors.unknownCardFlag";
    public const string InvalidCardFlagName = "errors.invalidCardFlagName";
    public const string EmptyPrerequisiteGroup = "errors.emptyPrerequisiteGroup";
    public const string SelfPrerequisite = "errors.selfPrerequisite";
    public const string DuplicatePrerequisite = "errors.duplicatePrerequisite";
    public const string UnknownPrerequisite = "errors.unknownPrerequisite";
    public const string PrerequisiteLoop = "errors.prerequisiteLoop";
    public const string ConcurrentChange = "errors.concurrentChange";
    public const string InvalidTalentLimit = "errors.invalidTalentLimit";
    public const string BaselineTalentArchived = "errors.baselineTalentArchived";
    public const string UnknownSpecies = "errors.unknownSpecies";
    public const string UnknownCharacterType = "errors.unknownCharacterType";
    public const string InvalidBaselineSkills = "errors.invalidBaselineSkills";
    public const string UnknownSkill = "errors.unknownSkill";
    public const string BaselineSkillArchived = "errors.baselineSkillArchived";

    public static ApiException ToApiException(CatalogOutcome outcome) =>
        outcome switch
        {
            CatalogOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            CatalogOutcome.StaleVersion => Create(StatusCodes.Status409Conflict, StaleVersion),
            CatalogOutcome.NameAlreadyUsed => Create(StatusCodes.Status409Conflict, NameAlreadyUsed),
            CatalogOutcome.InvalidName => Create(StatusCodes.Status400BadRequest, InvalidName),
            CatalogOutcome.InvalidDescription => Create(StatusCodes.Status400BadRequest, InvalidDescription),
            CatalogOutcome.InvalidCost => Create(StatusCodes.Status400BadRequest, InvalidCost),
            CatalogOutcome.UnknownTalent => Create(StatusCodes.Status400BadRequest, UnknownTalent),
            CatalogOutcome.TalentArchived => Create(StatusCodes.Status400BadRequest, TalentArchived),
            CatalogOutcome.UnknownCardFlag => Create(StatusCodes.Status400BadRequest, UnknownCardFlag),
            CatalogOutcome.InvalidCardFlagName => Create(StatusCodes.Status400BadRequest, InvalidCardFlagName),
            CatalogOutcome.EmptyPrerequisiteGroup => Create(StatusCodes.Status400BadRequest, EmptyPrerequisiteGroup),
            CatalogOutcome.SelfPrerequisite => Create(StatusCodes.Status400BadRequest, SelfPrerequisite),
            CatalogOutcome.DuplicatePrerequisite => Create(StatusCodes.Status400BadRequest, DuplicatePrerequisite),
            CatalogOutcome.UnknownPrerequisite => Create(StatusCodes.Status400BadRequest, UnknownPrerequisite),
            CatalogOutcome.PrerequisiteLoop => Create(StatusCodes.Status400BadRequest, PrerequisiteLoop),
            CatalogOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, ConcurrentChange),
            CatalogOutcome.InvalidTalentLimit => Create(StatusCodes.Status400BadRequest, InvalidTalentLimit),
            CatalogOutcome.BaselineTalentArchived => Create(StatusCodes.Status409Conflict, BaselineTalentArchived),
            CatalogOutcome.UnknownSpecies => Create(StatusCodes.Status400BadRequest, UnknownSpecies),
            CatalogOutcome.UnknownCharacterType => Create(StatusCodes.Status400BadRequest, UnknownCharacterType),
            CatalogOutcome.NotForThisList => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            CatalogOutcome.InvalidBaselineSkills => Create(StatusCodes.Status400BadRequest, InvalidBaselineSkills),
            CatalogOutcome.UnknownSkill => Create(StatusCodes.Status400BadRequest, UnknownSkill),
            CatalogOutcome.BaselineSkillArchived => Create(StatusCodes.Status409Conflict, BaselineSkillArchived),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    public static T Unwrap<T>(CatalogResult<T> result)
        where T : class =>
        result.Outcome == CatalogOutcome.Succeeded && result.Value is { } value
            ? value
            : throw ToApiException(result.Outcome);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
