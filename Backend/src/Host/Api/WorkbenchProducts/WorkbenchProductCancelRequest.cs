using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <param name="RequestId">The client request id; the same one again returns the first result.</param>
/// <param name="SawPrinted">Whether the administrator saw the product as printed, so nobody cancels a new card without
/// knowing.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorkbenchProductCancelRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] bool SawPrinted);
