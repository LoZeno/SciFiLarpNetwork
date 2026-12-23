namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <summary>
/// The identifiers of a <see cref="StorageDocument"/>, read alone so a list or a search does not load every file body.
/// </summary>
internal sealed record StorageKeys(Guid StorageId, Guid CharacterId, Guid NetworkId);
