using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="Version">The version that came with the levels.</param>
/// <param name="PlayedSeconds">How much of the game to go on with was played on this device; 0 when there is none.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadEncryptionStartRequest(
    [property: JsonRequired] long Version,
    [property: JsonRequired] int PlayedSeconds);
