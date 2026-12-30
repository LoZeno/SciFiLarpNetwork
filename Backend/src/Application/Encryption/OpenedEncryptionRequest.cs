using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>An encryption request as a helper sees it. It never holds the content or the owner's character.</summary>
/// <param name="GameId">This helper's game, for the client to keep its progress by.</param>
/// <param name="OwnerInboxName">The owner's inbox on the network; <see langword="null"/> when they have none there.</param>
/// <param name="IsMove">Whether it is for moving something into an encrypted folder, so there is no level to choose.</param>
/// <param name="Choices">The levels the helper can give, up to their own, with the time of each.</param>
/// <param name="MaxKeystrokesPerSecond">The keystroke cap of the minigame.</param>
public sealed record OpenedEncryptionRequest(
    Guid EncryptionRequestId,
    Guid GameId,
    EncryptedItemKind ItemKind,
    string? OwnerInboxName,
    bool IsMove,
    IReadOnlyList<EncryptionChoice> Choices,
    int MaxKeystrokesPerSecond);
