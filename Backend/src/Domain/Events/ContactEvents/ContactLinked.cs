namespace SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;

/// <summary>
/// <b>Add to contacts</b> met a contact added by hand with the sender's address, and the player linked it: its name and
/// notes stay, and it now follows the sender's inbox.
/// </summary>
/// <param name="LinkedInboxId">The sender's inbox, taken from the received message.</param>
public sealed record ContactLinked(Guid ContactListId, Guid ContactId, Guid LinkedInboxId, DateTimeOffset OccurredAtUtc);
