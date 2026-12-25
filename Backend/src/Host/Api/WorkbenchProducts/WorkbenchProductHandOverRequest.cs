using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <param name="RequestId">The client request id; the same one again returns the first result.</param>
/// <param name="PickupCode">The code the player shows, in any case.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorkbenchProductHandOverRequest([property: JsonRequired] Guid RequestId, string? PickupCode);
