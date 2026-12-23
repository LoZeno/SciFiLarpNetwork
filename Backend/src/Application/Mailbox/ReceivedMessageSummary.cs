namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>A message in the Inbox view. It never names the message's other recipients, nor how many there were.</summary>
public sealed record ReceivedMessageSummary(
    Guid MessageId,
    string Title,
    MailboxSender Sender,
    DateTimeOffset SentAtUtc,
    bool IsRead);
