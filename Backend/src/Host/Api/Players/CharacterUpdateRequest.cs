using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Api.Players;

/// <param name="Version">The character version the edit is based on; a stale version is rejected.</param>
/// <param name="DeathDate">Required when <paramref name="Status"/> is Dead; ignored otherwise.</param>
/// <param name="Kind">PC or NPC; omitted, the kind does not change.</param>
/// <param name="HasDefaultNetwork">Whether the character has the default network; only an NPC can be without it. Required, so an
/// omission cannot silently give the default network back.</param>
/// <param name="NetworkIds">The non-default networks. Required, so an omission cannot silently remove every network and
/// close its inboxes.</param>
/// <param name="Inboxes">The wanted inboxes; an unlisted inbox keeps its state unless its network is removed.</param>
/// <param name="StatValues">Values to set; the character's values for stats not listed are unchanged.</param>
/// <param name="Species">A species name; a new name creates the species.</param>
/// <param name="CharacterType">A character type name; a new name creates the character type.</param>
/// <param name="SpeciesEntryId">The species entry the client was shown, sent while its name is unchanged; keeps that
/// species even if it was renamed since.</param>
/// <param name="CharacterTypeEntryId">The same for the character type.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterUpdateRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Required] string Name,
    string? Title,
    string? Species,
    string? Gender,
    string? CharacterType,
    [property: JsonRequired] int ExperiencePoints,
    [property: JsonRequired] CharacterStatus Status,
    DateOnly? DeathDate,
    CharacterKind? Kind,
    [property: JsonRequired] bool HasDefaultNetwork,
    [property: JsonRequired] IReadOnlyList<Guid> NetworkIds,
    IReadOnlyList<InboxRequest>? Inboxes,
    IReadOnlyList<CharacterStatValueRequest>? StatValues,
    IReadOnlyList<NewCharacterStatRequest>? NewStats,
    Guid? SpeciesEntryId,
    Guid? CharacterTypeEntryId)
{
    public CharacterDefinition ToDefinition() =>
        new(
            Name,
            Title,
            Species,
            Gender,
            CharacterType,
            ExperiencePoints,
            Status,
            DeathDate,
            Kind,
            HasDefaultNetwork,
            NetworkIds,
            (Inboxes ?? []).Select(inbox => inbox.ToInput()).ToArray(),
            (StatValues ?? []).Select(value => value.ToInput()).ToArray(),
            (NewStats ?? []).Select(stat => stat.ToNewStat()).ToArray(),
            SpeciesEntryId,
            CharacterTypeEntryId);
}
