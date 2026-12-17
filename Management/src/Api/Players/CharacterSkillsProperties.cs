using SciFiLarpNetwork.Management.Api.CharacterCategories;

namespace SciFiLarpNetwork.Management.Api.Players;

/// <param name="FreePoints">Negative when a skill's cost was raised after it was bought.</param>
/// <param name="TalentLimit"><see langword="null"/> when the character has no talent limit.</param>
/// <param name="ExtraTalents">Talents allowed beyond the limit by bought and baseline skills that give an extra talent.</param>
/// <param name="CountedTalents">Picked talents that are not baseline talents.</param>
/// <param name="BaselineSkills">The baseline skills stored on the character from its species.</param>
/// <param name="Skills">The bought skills.</param>
/// <param name="SpeciesId"><see langword="null"/> when the character has no species.</param>
/// <param name="CharacterTypeId"><see langword="null"/> when the character has no character type.</param>
internal sealed record CharacterSkillsProperties(
    Guid CharacterId,
    string CharacterName,
    int ExperiencePoints,
    long FreePoints,
    int? TalentLimit,
    int ExtraTalents,
    int CountedTalents,
    IReadOnlyList<CharacterTalentProperties> Talents,
    IReadOnlyList<CharacterBaselineProperties> Baselines,
    IReadOnlyList<BaselineSkillProperties>? BaselineSkills,
    IReadOnlyList<CharacterSkillPurchaseProperties> Skills,
    Guid? SpeciesId,
    Guid? CharacterTypeId,
    long Version);
