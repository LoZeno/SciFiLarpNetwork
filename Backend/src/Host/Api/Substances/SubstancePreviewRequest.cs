using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Substances;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstancePreviewRequest(
    [property: JsonRequired] IReadOnlyList<Guid> SubstanceIds,
    [property: JsonRequired] int CopiesPerSubstance);
