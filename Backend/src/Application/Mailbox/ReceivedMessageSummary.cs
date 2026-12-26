namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>A message in the Inbox view. It never names the message's other recipients, nor how many there were.</summary>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
public sealed record ReceivedMessageSummary(
    Guid MessageId,
    string Title,
    MailboxSender Sender,
    DateTimeOffset SentAtUtc,
    bool IsRead,
    int EncryptionLevel);
