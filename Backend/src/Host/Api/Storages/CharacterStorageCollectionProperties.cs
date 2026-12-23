namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="Count">How many Storages the character has, open and closed.</param>
public sealed record CharacterStorageCollectionProperties(Guid CharacterId, int Count);
