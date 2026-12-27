using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="RequestId">Chosen by the client; sending it again returns the first approval.</param>
/// <param name="Level">The level to give, up to the helper's own.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EncryptionApprovalRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] int Level);
