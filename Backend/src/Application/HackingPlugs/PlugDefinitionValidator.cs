using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

public static class PlugDefinitionValidator
{
    /// <param name="previousMode">The usage mode the plug has now; <see langword="null"/> for a new plug.</param>
    /// <returns><see cref="PlugOutcome.Succeeded"/>, or the outcome of the first failed check.</returns>
    public static PlugOutcome Validate(PlugDefinition definition, PlugUsageMode? previousMode) =>
        !CatalogNames.IsValid(definition.Name) ? PlugOutcome.InvalidName
        : !PlugRules.IsValidLevel(definition.Power) ? PlugOutcome.InvalidLevel
        : !PlugRules.IsValidBoost(definition.Power) ? PlugOutcome.InvalidBoost
        : !PlugRules.IsValidCeiling(definition.Power) ? PlugOutcome.InvalidCeiling
        : !PlugRules.AreValidUses(definition.UsageMode, definition.RemainingUses, previousMode) ? PlugOutcome.InvalidRemainingUses
        : PlugOutcome.Succeeded;
}
