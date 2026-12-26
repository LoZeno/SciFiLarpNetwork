using SciFiLarpNetwork.Backend.Application.Encryption;

namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>The owner's confirmation of an approved encryption request for a folder or file.</summary>
/// <param name="Levels">The comparison the owner was shown; it is only compared, never saved.</param>
public sealed record StorageItemEncryption(EncryptionProof Proof, EncryptionComparison Levels);
