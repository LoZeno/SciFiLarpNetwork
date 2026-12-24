using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.ItemIdentification;

/// <param name="Code">The QR code of an item card as scanned; any other text is answered like an unknown code.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ItemIdentificationRequest(string? Code);
