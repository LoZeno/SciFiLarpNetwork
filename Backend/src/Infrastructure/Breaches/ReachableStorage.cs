using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>What the list of nodes needs of a <see cref="StorageDocument"/>, read without its file bodies.</summary>
/// <param name="ProtectionLevel"><see langword="null"/> in a document stored before Storages had levels.</param>
/// <param name="LevelRaisedVersion"><see langword="null"/> in a document stored before it was recorded.</param>
internal sealed record ReachableStorage(Guid StorageId, Guid CharacterId, int? ProtectionLevel, long? LevelRaisedVersion,
    long Version);
