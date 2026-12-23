namespace SciFiLarpNetwork.Backend.Api.Players;

/// <param name="StatTypes">Every stat type with its localized title, so a stat list can name each stat's type.</param>
public sealed record CharacterStatCollectionProperties(
    string Title,
    string Description,
    bool IncludesArchived,
    IReadOnlyList<RosterOption> StatTypes);
