using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Contacts;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="RequestId">The client request id whose answer never arrived.</param>
/// <param name="Action">What that request was for: <c>add</c>, <c>edit</c> or <c>remove</c>.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContactRequestCloseRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] ContactAction Action);
