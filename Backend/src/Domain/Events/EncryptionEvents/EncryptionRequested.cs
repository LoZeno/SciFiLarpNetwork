using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;

/// <summary>A character asked for help to encrypt a folder, a file or a message.</summary>
/// <param name="Code">What a helper types or scans, without separators.</param>
/// <param name="OwnerSessionId">The owner's character session, and so their device; the request ends with it.</param>
/// <param name="ItemId">The folder or file; <see langword="null"/> for a message, whose draft the server never keeps.</param>
/// <param name="DestinationFolderId">
/// The encrypted folder the item is to be moved into (SPEC-73); <see langword="null"/> when the item itself gets a level.
/// </param>
/// <param name="InboxId">The sending inbox; <see langword="null"/> for a folder or file.</param>
public sealed record EncryptionRequested(
    Guid EncryptionRequestId,
    string Code,
    Guid OwnerCharacterId,
    Guid NetworkId,
    Guid OwnerSessionId,
    EncryptedItemKind ItemKind,
    Guid? ItemId,
    Guid? InboxId,
    Guid? DestinationFolderId,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
