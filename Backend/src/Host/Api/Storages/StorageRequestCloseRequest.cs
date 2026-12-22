using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="RequestId">The client request id whose answer never arrived.</param>
/// <param name="Action">What that request was for, such as <c>addFile</c> or <c>removeFolder</c>.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StorageRequestCloseRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] StorageAction Action);
