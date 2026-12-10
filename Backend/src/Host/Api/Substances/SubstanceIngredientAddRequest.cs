using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="Version">The substance version the change is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceIngredientAddRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [property: JsonRequired] Guid SubstanceId,
    [property: JsonRequired] int Quantity);
