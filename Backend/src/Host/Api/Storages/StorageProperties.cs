namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="StorageId">The Storage's own random identifier.</param>
/// <param name="ProtectionLevel">The level of the Storage itself; 0 while it is not protected (SPEC-69).</param>
public sealed record StorageProperties(
    Guid StorageId,
    int ProtectionLevel,
    int MaximumNameLength,
    int MaximumBodyLength,
    int MaximumItems);
