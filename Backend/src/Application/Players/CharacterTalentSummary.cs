namespace SciFiLarpNetwork.Backend.Application.Players;

/// <param name="IsPicked">Whether the talent was picked; only picked talents can be removed.</param>
/// <param name="IsBaseline">Whether the character has the talent as a baseline talent of its species or character type.</param>
public sealed record CharacterTalentSummary(Guid TalentId, string Name, bool IsArchived, bool IsPicked, bool IsBaseline);
