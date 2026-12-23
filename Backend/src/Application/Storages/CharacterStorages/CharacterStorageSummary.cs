namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <summary>One Storage of a character, named by its network.</summary>
/// <param name="IsOpen">Whether the character has the network; losing the network closes the Storage and keeps its files.</param>
/// <param name="StorageId">
/// The Storage's own identifier, shown to hackers as <c>#&lt;guid&gt;@&lt;network code&gt;</c>; <see langword="null"/> while
/// nobody has used the Storage, as it is given one only on first use.
/// </param>
public sealed record CharacterStorageSummary(Guid NetworkId, string NetworkName, string NetworkCode, bool IsOpen,
    Guid? StorageId);
