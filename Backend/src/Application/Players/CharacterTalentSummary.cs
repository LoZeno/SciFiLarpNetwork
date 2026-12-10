namespace SciFiLarpNetwork.Backend.Application.Players;

/// <param name="IsPicked">Whether the talent was picked; only picked talents can be removed.</param>
/// <param name="IsBaseline">Whether the character has the talent as the baseline talent of its character type.</param>
public sealed record CharacterTalentSummary(Guid TalentId, string Name, bool IsArchived, bool IsPicked, bool IsBaseline);
