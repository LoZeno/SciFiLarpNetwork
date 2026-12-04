using SciFiLarpNetwork.Backend.Domain.Conditions;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.Conditions;

public static class ConditionDefinitionValidator
{
    /// <returns><see cref="ConditionOutcome.Succeeded"/> when the name and description are valid; otherwise the outcome
    /// of the first failed check.</returns>
    public static ConditionOutcome Validate(ConditionDefinition definition) =>
        !CatalogNames.IsValid(definition.Name) ? ConditionOutcome.InvalidName
        : !ConditionTexts.IsValidDescription(definition.Description) ? ConditionOutcome.InvalidDescription
        : ConditionOutcome.Succeeded;
}
