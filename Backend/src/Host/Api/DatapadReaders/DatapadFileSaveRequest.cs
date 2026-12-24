using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="RequestId">
/// Chosen by the client; the same id again returns the first copy. A save whose answer never arrived is settled with the
/// Storage's closed requests and the action <c>copy</c>.
/// </param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadFileSaveRequest([property: JsonRequired] Guid RequestId);
