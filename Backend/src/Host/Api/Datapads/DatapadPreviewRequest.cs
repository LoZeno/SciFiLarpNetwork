using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadPreviewRequest(
    [property: JsonRequired] IReadOnlyList<Guid> DatapadIds,
    [property: JsonRequired] int CopiesPerDatapad);
