namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>What a contact command saved. A repeated request gets the first one's result.</summary>
/// <param name="Version">The contact's version after the command; for a removal, the version that was removed.</param>
public sealed record SavedContact(Guid ContactId, long Version);
