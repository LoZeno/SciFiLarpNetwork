using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>What a helper is told about a request: never the content, nor whose character it is.</summary>
/// <param name="GameId">This helper's game, for the client to keep its progress by.</param>
/// <param name="OwnerInboxName">The owner's inbox on this network; <see langword="null"/> when they have none.</param>
/// <param name="IsMove">Whether it is for moving something into an encrypted folder, so there is one level only.</param>
/// <param name="Choices">The levels the helper can give, with the shortest time of each.</param>
/// <param name="MaxKeystrokesPerSecond">How many keys the minigame takes each second.</param>
public sealed record OpenedEncryptionRequestProperties(
    Guid EncryptionRequestId,
    Guid GameId,
    EncryptedItemKind ItemKind,
    string? OwnerInboxName,
    bool IsMove,
    IReadOnlyList<EncryptionChoice> Choices,
    int MaxKeystrokesPerSecond);
