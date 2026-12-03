using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <param name="PrintId">Chosen by the client once per print, so a repeated request makes no extra copies.</param>
/// <param name="DatapadIds">The datapads to print, in print order.</param>
/// <param name="CopiesPerDatapad">How many copies of every datapad to make, from 1 to 50.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadPrintRequest(
    [property: JsonRequired] Guid PrintId,
    [property: JsonRequired] IReadOnlyList<Guid> DatapadIds,
    [property: JsonRequired] int CopiesPerDatapad);
