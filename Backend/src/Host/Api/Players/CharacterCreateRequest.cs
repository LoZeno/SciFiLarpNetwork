using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Api.Players;

/// <summary>A new character is always Active.</summary>
/// <param name="Kind">PC or NPC; omitted, it is PC when the player's type is Player and NPC otherwise.</param>
/// <param name="HasDefaultNetwork">Whether the character has the default network; only an NPC can be without it.</param>
/// <param name="NetworkIds">The non-default networks.</param>
/// <param name="Species">A species name; a new name creates the species.</param>
/// <param name="CharacterType">A character type name; a new name creates the character type.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterCreateRequest(
    [Required] string Name,
    string? Title,
    string? Species,
    string? Gender,
    string? CharacterType,
    [property: JsonRequired] int ExperiencePoints,
    CharacterKind? Kind,
    bool? HasDefaultNetwork,
    IReadOnlyList<Guid>? NetworkIds,
    IReadOnlyList<InboxRequest>? Inboxes,
    IReadOnlyList<CharacterStatValueRequest>? StatValues,
    IReadOnlyList<NewCharacterStatRequest>? NewStats)
{
    public CharacterDefinition ToDefinition() =>
        new(
            Name,
            Title,
            Species,
            Gender,
            CharacterType,
            ExperiencePoints,
            CharacterStatus.Active,
            DeathDate: null,
            Kind,
            HasDefaultNetwork ?? true,
            NetworkIds ?? [],
            (Inboxes ?? []).Select(inbox => inbox.ToInput()).ToArray(),
            (StatValues ?? []).Select(value => value.ToInput()).ToArray(),
            (NewStats ?? []).Select(stat => stat.ToNewStat()).ToArray());
}
