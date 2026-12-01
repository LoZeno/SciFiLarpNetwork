using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="PrintId">Chosen by the client once per print, so a repeated request makes no extra copies.</param>
/// <param name="SubstanceIds">The substances to print, in print order; all must use the same card kind.</param>
/// <param name="CopiesPerSubstance">How many copies of every substance to make, from 1 to 50.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstancePrintRequest(
    [property: JsonRequired] Guid PrintId,
    [property: JsonRequired] IReadOnlyList<Guid> SubstanceIds,
    [property: JsonRequired] int CopiesPerSubstance);
