namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

/// <summary>A folder or a file got a new encryption level, which replaces its old one.</summary>
/// <param name="HelperCharacterId">Who approved the encryption; it may be the owner.</param>
public sealed record StorageItemEncrypted(
    Guid StorageStreamId,
    Guid ItemId,
    int Level,
    Guid HelperCharacterId,
    Guid EncryptionRequestId,
    DateTimeOffset OccurredAtUtc);
