using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="Code">The request code, typed or scanned, in any letter case.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EncryptionRequestOpenRequest(string? Code);
