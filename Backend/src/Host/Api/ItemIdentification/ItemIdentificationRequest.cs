using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.ItemIdentification;

/// <param name="Code">The QR code or the printed code of an item card; any other text is answered like an unknown code.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ItemIdentificationRequest(string? Code);
