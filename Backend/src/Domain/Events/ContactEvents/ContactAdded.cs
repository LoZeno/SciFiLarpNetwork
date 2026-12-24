namespace SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;

/// <summary>A contact added by hand, or with <b>Add to contacts</b> from a received message.</summary>
/// <param name="Address">The address as typed, or the sender's address when the contact was added.</param>
/// <param name="LinkedInboxId">
/// The sender's inbox, taken from the received message, which the contact then follows through renames;
/// <see langword="null"/> for a contact added by hand.
/// </param>
public sealed record ContactAdded(
    Guid ContactListId,
    Guid InboxId,
    Guid ContactId,
    string Name,
    string Address,
    string? Notes,
    DateTimeOffset OccurredAtUtc,
    Guid? LinkedInboxId = null);
