using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>What a helper is told about a request: never the content, nor whose character it is.</summary>
/// <param name="OwnerInboxName">The owner's inbox on this network; <see langword="null"/> when they have none.</param>
/// <param name="Level">The level the helper would give, and how many keys the minigame asks for.</param>
public sealed record OpenedEncryptionRequestProperties(
    Guid EncryptionRequestId,
    EncryptedItemKind ItemKind,
    string? OwnerInboxName,
    int Level);
