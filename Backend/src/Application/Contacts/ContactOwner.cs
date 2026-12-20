namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>
/// Whose contacts: those of the character's inbox on the network. The caller takes both from the player's session, never
/// from the request, so a player only ever reaches their own contacts.
/// </summary>
public sealed record ContactOwner(Guid CharacterId, Guid NetworkId);
