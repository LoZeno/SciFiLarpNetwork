using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>The baseline talent a character has from its species or its character type.</summary>
/// <param name="EntryName">The name of the character's species or character type.</param>
/// <param name="TalentId">The baseline talent stored on the character; <see langword="null"/> when it has none.</param>
/// <param name="CurrentTalentId">The entry's baseline talent now, which Update baseline talents would store.</param>
public sealed record CharacterBaselineSummary(
    CharacterCategoryList List,
    string EntryName,
    Guid? TalentId,
    string? TalentName,
    Guid? CurrentTalentId,
    string? CurrentTalentName)
{
    public bool IsOutOfDate => TalentId != CurrentTalentId;
}
