using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="Version">The substance version the edit is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceUpdateRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Required] string Name,
    [property: JsonRequired] Guid SubstanceTypeId,
    [property: JsonRequired] Guid RarityId,
    string? Description,
    string? Effect,
    [property: JsonRequired] int Cost,
    DateOnly? ExpiresOn,
    [property: JsonRequired] SubstanceUseMode UseMode,
    [property: JsonRequired] int Efficacy,
    [property: JsonRequired] int RecipeLevel)
{
    public SubstanceDefinition ToDefinition() =>
        new(Name, SubstanceTypeId, RarityId, Description, Effect, Cost, ExpiresOn, UseMode, Efficacy, RecipeLevel);
}
