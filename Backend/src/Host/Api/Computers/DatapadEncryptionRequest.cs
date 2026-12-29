using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="RequestId">Chosen by the client; sending it again returns the first result.</param>
/// <param name="Level">The new level, up to the character's own.</param>
/// <param name="Version">The version that came with the levels.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadEncryptionRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] int Level,
    [property: JsonRequired] long Version);
