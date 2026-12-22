namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>The folder or file a command changed, and its version after the change.</summary>
public sealed record SavedStorageItem(Guid ItemId, long Version);
