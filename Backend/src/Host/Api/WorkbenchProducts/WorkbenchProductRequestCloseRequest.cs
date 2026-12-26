using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Workbenches;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <param name="RequestId">The client request id whose answer never arrived.</param>
/// <param name="Action">What that request was for: <c>handOver</c> or <c>cancel</c>.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorkbenchProductRequestCloseRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] WorkbenchProductAction Action);
