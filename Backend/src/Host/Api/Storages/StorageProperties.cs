namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="StorageId">The Storage's own random identifier.</param>
public sealed record StorageProperties(Guid StorageId, int MaximumNameLength, int MaximumBodyLength, int MaximumItems);
