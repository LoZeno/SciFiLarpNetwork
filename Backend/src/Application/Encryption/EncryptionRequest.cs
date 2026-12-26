using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>An encryption request as its owner sees it.</summary>
/// <param name="SecondsLeft">The rest of its time by the server's clock; 0 once it is over.</param>
/// <param name="Level">The level the helper gave; <see langword="null"/> until it is approved.</param>
/// <param name="OwnLevel">
/// The level the owner would give, while the request is open and the owner has Access Cybersecurity; otherwise
/// <see langword="null"/>.
/// </param>
/// <param name="Comparison">
/// What the approved level does to the folder or file; <see langword="null"/> for a message, before the approval, and when
/// the item was removed.
/// </param>
public sealed record EncryptionRequest(
    Guid EncryptionRequestId,
    string Code,
    EncryptedItemKind ItemKind,
    EncryptionRequestState State,
    int SecondsLeft,
    int? Level,
    int? OwnLevel,
    EncryptionComparison? Comparison);
