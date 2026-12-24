using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="AccessCode">
/// The datapad's access code as typed, or the QR code of one of its cards as scanned; text that is written like neither is
/// answered like an unknown code.
/// </param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DatapadOpenRequest(string? AccessCode);
