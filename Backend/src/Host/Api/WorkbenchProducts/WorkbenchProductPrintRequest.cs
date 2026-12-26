using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <param name="PrintId">Chosen by the client once per print, so a repeated submission does not print twice.</param>
/// <param name="ProductIds">The waiting products to print, one card each.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorkbenchProductPrintRequest(
    [property: JsonRequired] Guid PrintId,
    [property: JsonRequired] IReadOnlyList<Guid> ProductIds);
