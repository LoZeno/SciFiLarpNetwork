using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <param name="Species">The species name: an existing entry, or a new name that creates one.</param>
/// <param name="CharacterType">The character type name: an existing entry, or a new name that creates one.</param>
/// <param name="DeathDate">Required when <paramref name="Status"/> is Dead; ignored otherwise.</param>
/// <param name="Kind">PC or NPC. <see langword="null"/> keeps the current kind; on creation it picks PC when
/// the player's type is Player and NPC otherwise.</param>
/// <param name="HasDefaultNetwork">Whether the character has the default network. Only an NPC can be without it.</param>
/// <param name="NetworkIds">The non-default networks. The current default network is never stored on a character.</param>
/// <param name="Inboxes">The wanted inboxes, at most one per network.</param>
/// <param name="StatValues">Values to set; the character's values for stats not listed are unchanged.</param>
/// <param name="SpeciesEntryId">The species entry the client was shown, sent while its name is unchanged: when it is
/// the character's species, that species is kept even if it was renamed since, and <paramref name="Species"/> is not
/// looked up.</param>
/// <param name="CharacterTypeEntryId">The same for the character type.</param>
public sealed record CharacterDefinition(
    string Name,
    string? Title,
    string? Species,
    string? Gender,
    string? CharacterType,
    int ExperiencePoints,
    CharacterStatus Status,
    DateOnly? DeathDate,
    CharacterKind? Kind,
    bool HasDefaultNetwork,
    IReadOnlyList<Guid> NetworkIds,
    IReadOnlyList<InboxInput> Inboxes,
    IReadOnlyList<CharacterStatInput> StatValues,
    IReadOnlyList<NewCharacterStat> NewStats,
    Guid? SpeciesEntryId = null,
    Guid? CharacterTypeEntryId = null);
