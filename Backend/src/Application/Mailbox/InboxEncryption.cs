using SciFiLarpNetwork.Backend.Application.Encryption;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>The owner's confirmation of an approved encryption request for their inbox.</summary>
/// <param name="Levels">The comparison the owner was shown; it is only compared, never saved.</param>
public sealed record InboxEncryption(EncryptionProof Proof, EncryptionComparison Levels);
