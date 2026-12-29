using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Mailbox;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <summary>The owner's confirmation. The levels are only compared; the level saved comes from the encryption request.</summary>
/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="EncryptionRequestId">The approved encryption request.</param>
/// <param name="Version">The version of the inbox level the owner was shown.</param>
/// <param name="LevelBefore">The level of the inbox the owner was shown.</param>
/// <param name="LevelAfter">The level the owner was shown for after the encryption.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record InboxEncryptionConfirmRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] Guid EncryptionRequestId,
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Range(0, int.MaxValue)][property: JsonRequired] int LevelBefore,
    [Range(0, int.MaxValue)][property: JsonRequired] int LevelAfter)
{
    public InboxEncryption ToEncryption(Guid ownerSessionId) =>
        new(new EncryptionProof(EncryptionRequestId, ownerSessionId),
            new EncryptionComparison(Version, LevelBefore, LevelAfter));
}
