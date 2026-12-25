using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <param name="RequestId">The client request id; the same one again returns the first attempt.</param>
/// <param name="CardIds">The cards on the bench, one for each unit of the mix.</param>
/// <param name="SawFailureWarning">Whether the player was told that a mix that makes nothing uses up its cards, so nobody
/// loses cards without knowing.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorkbenchStartRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] IReadOnlyList<Guid> CardIds,
    [property: JsonRequired] bool SawFailureWarning);
