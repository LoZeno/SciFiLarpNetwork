namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>
/// The signed-in character and the network it is signed in to, both taken from the character session, never from the
/// request. The mailbox is that character's inbox on that network, which must be open.
/// </summary>
public sealed record MessageOwner(Guid CharacterId, Guid NetworkId);
