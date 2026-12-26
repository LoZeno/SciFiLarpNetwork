namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <summary>One encryption of a folder or file.</summary>
public sealed record StoredEncryption(Guid HelperCharacterId, int Level, DateTimeOffset EncryptedAtUtc);
