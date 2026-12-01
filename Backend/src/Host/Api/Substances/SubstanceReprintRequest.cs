using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="CopyIds">The copies to print again, in print order; all must use the same card kind.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceReprintRequest([property: JsonRequired] IReadOnlyList<Guid> CopyIds);
