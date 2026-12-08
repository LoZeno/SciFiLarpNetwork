using SciFiLarpNetwork.Backend.Domain.CharacterSkills;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <param name="TalentIds">Every picked talent of the character, in the order they are shown.</param>
/// <param name="Purchases">Every skill the character bought; each skill at most once.</param>
/// <param name="UpdateBaselines">
/// Whether to replace the stored baseline skills and baseline talent with the current ones of the character's species
/// and character type.
/// </param>
public sealed record CharacterSkillsDefinition(
    IReadOnlyList<Guid> TalentIds,
    IReadOnlyList<SkillPurchase> Purchases,
    bool UpdateBaselines = false);
