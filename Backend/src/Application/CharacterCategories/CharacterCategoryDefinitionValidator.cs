using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

public static class CharacterCategoryDefinitionValidator
{
    /// <returns><see cref="CatalogOutcome.Succeeded"/> when the name and talent limit are valid; otherwise the outcome
    /// of the first failed check.</returns>
    public static CatalogOutcome Validate(CharacterCategoryDefinition definition) =>
        !CatalogNames.IsValid(definition.Name) ? CatalogOutcome.InvalidName
        : !TalentLimits.IsValid(definition.TalentLimit) ? CatalogOutcome.InvalidTalentLimit
        : CatalogOutcome.Succeeded;
}
