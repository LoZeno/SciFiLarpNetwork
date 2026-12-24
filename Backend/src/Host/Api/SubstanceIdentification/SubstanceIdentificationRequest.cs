using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.SubstanceIdentification;

/// <param name="Code">The QR code or the printed code of a substance card; any other text is answered like an unknown code.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceIdentificationRequest(string? Code);
