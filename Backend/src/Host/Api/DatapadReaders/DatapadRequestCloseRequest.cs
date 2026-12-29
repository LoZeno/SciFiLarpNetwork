using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="RequestId">The client request id of a delete whose answer never arrived.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadRequestCloseRequest([property: JsonRequired] Guid RequestId);
