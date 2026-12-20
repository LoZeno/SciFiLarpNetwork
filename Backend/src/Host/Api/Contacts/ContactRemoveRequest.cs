using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="Version">The contact version the player saw; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContactRemoveRequest(
    [property: JsonRequired] Guid RequestId,
    [Range(1, long.MaxValue)][property: JsonRequired] long Version);
