using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

public static class CharacterCategoryDefinitionValidator
{
    /// <returns><see cref="CatalogOutcome.Succeeded"/> when the name, and the fields of the entry's list, are valid,
    /// and the other list's fields are empty; otherwise the outcome of the first failed check. Whether each baseline
    /// skill exists and allows its count is checked against the catalog.</returns>
    public static CatalogOutcome Validate(CharacterCategoryList list, CharacterCategoryDefinition definition) =>
        !CatalogNames.IsValid(definition.Name) ? CatalogOutcome.InvalidName
        : list == CharacterCategoryList.Species ? ValidateSpecies(definition)
        : ValidateCharacterType(definition);

    private static CatalogOutcome ValidateSpecies(CharacterCategoryDefinition definition) =>
        definition.TalentLimit is not null || definition.BaselineTalentId is not null ? CatalogOutcome.NotForThisList
        : !BaselineSkill.AreValid(definition.BaselineSkills) ? CatalogOutcome.InvalidBaselineSkills
        : CatalogOutcome.Succeeded;

    private static CatalogOutcome ValidateCharacterType(CharacterCategoryDefinition definition) =>
        definition.BaselineSkills.Count > 0 ? CatalogOutcome.NotForThisList
        : !TalentLimits.IsValid(definition.TalentLimit) ? CatalogOutcome.InvalidTalentLimit
        : CatalogOutcome.Succeeded;
}
