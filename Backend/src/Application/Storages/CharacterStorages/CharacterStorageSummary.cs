namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <summary>One Storage of a character, named by its network.</summary>
/// <param name="IsOpen">Whether the character has the network; losing the network closes the Storage and keeps its files.</param>
public sealed record CharacterStorageSummary(Guid NetworkId, string NetworkName, string NetworkCode, bool IsOpen);
