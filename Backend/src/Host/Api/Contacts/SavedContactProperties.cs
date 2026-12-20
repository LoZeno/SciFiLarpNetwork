namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <summary>What a contact request saved; a repeated request gets the first one's answer.</summary>
public sealed record SavedContactProperties(Guid ContactId, long Version);
