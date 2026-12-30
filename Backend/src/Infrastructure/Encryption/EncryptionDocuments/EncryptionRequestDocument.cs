using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;

/// <param name="Code">The code without separators; no two requests ever share one.</param>
/// <param name="ItemId">The folder or file; <see langword="null"/> for a message.</param>
/// <param name="InboxId">The sending inbox; <see langword="null"/> for a folder or file.</param>
/// <param name="DestinationFolderId">The encrypted folder to move the item into; <see langword="null"/> to encrypt the item itself.</param>
/// <param name="State">Never <see cref="EncryptionRequestState.Expired"/>, which <paramref name="ExpiresAtUtc"/> tells.</param>
/// <param name="HelperCharacterId">Who approved it.</param>
/// <param name="Level">The level that helper gave; kept after the request is used, for a repeated approval.</param>
public sealed record EncryptionRequestDocument(
    Guid Id,
    string Code,
    Guid OwnerCharacterId,
    Guid NetworkId,
    Guid OwnerSessionId,
    EncryptedItemKind ItemKind,
    Guid? ItemId,
    Guid? InboxId,
    Guid? DestinationFolderId,
    EncryptionRequestState State,
    Guid? HelperCharacterId,
    int? Level,
    DateTimeOffset ExpiresAtUtc)
{
    /// <summary>The opening of each helper who opened it.</summary>
    public IReadOnlyDictionary<Guid, StoredEncryptionOpening> Openings { get; init; } =
        new Dictionary<Guid, StoredEncryptionOpening>();

    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
