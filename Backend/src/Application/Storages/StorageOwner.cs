namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>
/// Whose Storage: the character's on the network. The caller takes both from the player's session, never from the
/// request, so a player only ever reaches their own Storage on the signed-in network.
/// </summary>
public sealed record StorageOwner(Guid CharacterId, Guid NetworkId);
