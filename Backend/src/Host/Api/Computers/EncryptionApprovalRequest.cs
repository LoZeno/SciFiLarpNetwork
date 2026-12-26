using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="RequestId">Chosen by the client; sending it again returns the first approval.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EncryptionApprovalRequest([property: JsonRequired] Guid RequestId);
