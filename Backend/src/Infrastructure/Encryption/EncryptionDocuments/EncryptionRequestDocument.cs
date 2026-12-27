using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;

/// <param name="Code">The code without separators; no two requests ever share one.</param>
/// <param name="ItemId">The folder or file; <see langword="null"/> for a message.</param>
/// <param name="InboxId">The sending inbox; <see langword="null"/> for a folder or file.</param>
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
    EncryptionRequestState State,
    Guid? HelperCharacterId,
    int? Level,
    DateTimeOffset ExpiresAtUtc)
{
    /// <summary>The longest time each helper who opened it got for their game.</summary>
    public IReadOnlyDictionary<Guid, TimeSpan> HelperLifetimes { get; init; } = new Dictionary<Guid, TimeSpan>();

    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
