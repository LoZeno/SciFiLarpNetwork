namespace SciFiLarpNetwork.Management.Api.Players;

/// <summary>The baseline talent a character stores from its species or character type, and the entry's current one.</summary>
/// <param name="List">"species" or "characterType".</param>
internal sealed record CharacterBaselineProperties(
    string List,
    string EntryName,
    Guid? TalentId,
    string? TalentName,
    Guid? CurrentTalentId,
    string? CurrentTalentName,
    bool IsOutOfDate);
