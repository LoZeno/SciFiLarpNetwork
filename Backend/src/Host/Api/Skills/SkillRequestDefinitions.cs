using SciFiLarpNetwork.Backend.Application.Skills;

namespace SciFiLarpNetwork.Backend.Api.Skills;

internal static class SkillRequestDefinitions
{
    extension(ISkillRequest request)
    {
        public SkillDefinition ToDefinition() =>
            new(
                request.Name,
                request.Description,
                request.Cost,
                request.IsMultiPurchase ?? false,
                request.IsAdvanced ?? false,
                request.TalentIds ?? [],
                request.GameFlags ?? [],
                request.CardFlagIds ?? [],
                request.NewCardFlagNames ?? [],
                request.PrerequisiteGroups ?? []);
    }
}
