using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.Skills;

internal interface ISkillRequest
{
    string Name { get; }
    string? Description { get; }
    int Cost { get; }
    bool? IsMultiPurchase { get; }
    bool? IsAdvanced { get; }
    Guid[]? TalentIds { get; }
    GameFlag[]? GameFlags { get; }
    Guid[]? CardFlagIds { get; }
    string[]? NewCardFlagNames { get; }
    Guid[][]? PrerequisiteGroups { get; } // NOSONAR S2368: Guid[][] is the stored-event and JSON shape of prerequisite groups
}
