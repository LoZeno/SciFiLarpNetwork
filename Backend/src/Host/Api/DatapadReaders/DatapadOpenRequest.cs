using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="AccessCode">As typed; one that is not written like an access code is answered like an unknown one.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadOpenRequest(string? AccessCode);
