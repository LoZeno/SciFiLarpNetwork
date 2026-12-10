namespace SciFiLarpNetwork.Management.Api.Players;

/// <param name="IsPicked">Whether the talent was picked by hand; a baseline talent may also be picked.</param>
/// <param name="IsBaseline">Whether the character has the talent as the baseline talent of its character type.</param>
internal sealed record CharacterTalentProperties(Guid TalentId, string Name, bool IsArchived, bool IsPicked, bool IsBaseline);
