using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="Version">The version that came with the levels.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadEncryptionStartRequest([property: JsonRequired] long Version);
