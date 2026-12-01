using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="PrintId">The earlier print whose copies are printed again.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstancePrintReprintRequest([property: JsonRequired] Guid PrintId);
