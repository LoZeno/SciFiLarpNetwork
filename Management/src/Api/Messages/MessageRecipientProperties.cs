namespace SciFiLarpNetwork.Management.Api.Messages;

/// <param name="Address">The address the message was sent to.</param>
/// <param name="Inbox">The inbox the message reached; missing when it was not delivered.</param>
internal sealed record MessageRecipientProperties(string Address, bool IsDelivered, MessageInboxProperties? Inbox);
