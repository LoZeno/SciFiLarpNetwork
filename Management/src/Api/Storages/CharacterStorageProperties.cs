namespace SciFiLarpNetwork.Management.Api.Storages;

/// <summary>One Storage of a character, named by its network.</summary>
/// <param name="IsOpen">Whether the character still has the network; a closed Storage keeps its files.</param>
/// <param name="StorageId">The identifier hackers see in the Storage label; <see langword="null"/> while nobody has used it.</param>
internal sealed record CharacterStorageProperties(Guid NetworkId, string NetworkName, string NetworkCode, bool IsOpen,
    Guid? StorageId = null);
