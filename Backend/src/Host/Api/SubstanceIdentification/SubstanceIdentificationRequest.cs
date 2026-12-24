using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.SubstanceIdentification;

/// <param name="Code">The QR code of a substance card as scanned; any other text is answered like an unknown code.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceIdentificationRequest(string? Code);
