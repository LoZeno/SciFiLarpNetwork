namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <param name="ExpectedVersion">The contact's version the player was shown.</param>
/// <param name="MessageId">The received message whose sender the contact is linked to.</param>
public sealed record ContactLink(Guid ContactId, long ExpectedVersion, Guid MessageId);
