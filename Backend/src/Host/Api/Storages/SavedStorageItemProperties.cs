namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <summary>What a Storage request saved; a repeated request gets the first one's answer.</summary>
public sealed record SavedStorageItemProperties(Guid ItemId, long Version);
