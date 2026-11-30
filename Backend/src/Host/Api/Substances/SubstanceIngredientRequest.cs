using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Substances;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceIngredientRequest([property: JsonRequired] Guid SubstanceId, [property: JsonRequired] int Quantity);
