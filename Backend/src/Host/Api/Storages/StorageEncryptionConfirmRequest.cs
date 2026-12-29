using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <summary>The owner's confirmation. The levels are only compared; the level saved comes from the encryption request.</summary>
/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="EncryptionRequestId">The approved encryption request.</param>
/// <param name="Version">The version of the folder or file, or of the Storage's level, the owner was shown.</param>
/// <param name="LevelBefore">The effective level the owner was shown.</param>
/// <param name="LevelAfter">The effective level the owner was shown for after the encryption.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StorageEncryptionConfirmRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] Guid EncryptionRequestId,
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Range(0, int.MaxValue)][property: JsonRequired] int LevelBefore,
    [Range(0, int.MaxValue)][property: JsonRequired] int LevelAfter)
{
    public StorageItemEncryption ToEncryption(Guid ownerSessionId) =>
        new(new EncryptionProof(EncryptionRequestId, ownerSessionId),
            new EncryptionComparison(Version, LevelBefore, LevelAfter));
}
