using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

public static class SubstanceDefinitionValidator
{
    /// <returns><see cref="SubstanceOutcome.Succeeded"/> when every typed detail is valid; otherwise the outcome of the
    /// first failed check. Whether the type and rarity exist is checked against the catalog.</returns>
    public static SubstanceOutcome Validate(SubstanceDefinition definition) =>
        !CatalogNames.IsValid(definition.Name) ? SubstanceOutcome.InvalidName
        : !ItemTexts.IsValidText(definition.Description) ? SubstanceOutcome.InvalidDescription
        : !ItemTexts.IsValidText(definition.Effect) ? SubstanceOutcome.InvalidEffect
        : !ItemTexts.IsValidCost(definition.Cost) ? SubstanceOutcome.InvalidCost
        : !SubstanceTexts.IsValidUseMode(definition.UseMode) ? SubstanceOutcome.InvalidUseMode
        : !SubstanceTexts.IsValidEfficacy(definition.Efficacy) ? SubstanceOutcome.InvalidEfficacy
        : !RecipeLevels.IsValid(definition.RecipeLevel) ? SubstanceOutcome.InvalidRecipeLevel
        : SubstanceOutcome.Succeeded;
}
