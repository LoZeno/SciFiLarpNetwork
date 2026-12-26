namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="SenderAddress">The sender's inbox as it is called now; never its character.</param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
public sealed record ReceivedMessageSummaryProperties(
    Guid MessageId,
    string Title,
    string SenderAddress,
    DateTimeOffset SentAtUtc,
    bool IsRead,
    int EncryptionLevel);
