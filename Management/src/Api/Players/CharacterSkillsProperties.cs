namespace SciFiLarpNetwork.Management.Api.Players;

/// <param name="FreePoints">Negative when a skill's cost was raised after it was bought.</param>
/// <param name="TalentLimit"><see langword="null"/> when the character has no talent limit.</param>
/// <param name="ExtraTalents">Talents allowed beyond the limit by skills that give an extra talent.</param>
/// <param name="CountedTalents">Picked talents that are not baseline talents.</param>
internal sealed record CharacterSkillsProperties(
    Guid CharacterId,
    string CharacterName,
    int ExperiencePoints,
    long FreePoints,
    int? TalentLimit,
    int ExtraTalents,
    int CountedTalents,
    IReadOnlyList<CharacterTalentProperties> Talents,
    IReadOnlyList<CharacterBaselineProperties> BaselineTalents,
    IReadOnlyList<CharacterSkillPurchaseProperties> Skills,
    long Version);
