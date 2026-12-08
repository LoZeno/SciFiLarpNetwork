namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <param name="Address">The address as given when the message was sent.</param>
/// <param name="Inbox">The inbox the message reached; <see langword="null"/> when it was not delivered.</param>
public sealed record MessageRecipientDetails(string Address, bool IsDelivered, MessageInbox? Inbox);
