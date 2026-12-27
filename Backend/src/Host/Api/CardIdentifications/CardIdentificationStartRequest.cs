using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.CardIdentifications;

/// <param name="RequestId">The client request id; the same one again returns the first identification.</param>
/// <param name="Code">The QR code or the printed code of a card; any other text is answered like an unknown code.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CardIdentificationStartRequest([property: JsonRequired] Guid RequestId, string? Code);
