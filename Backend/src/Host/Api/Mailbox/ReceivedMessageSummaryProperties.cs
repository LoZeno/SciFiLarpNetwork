namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="SenderAddress">The sender's inbox as it is called now; never its character.</param>
public sealed record ReceivedMessageSummaryProperties(
    Guid MessageId,
    string Title,
    string SenderAddress,
    DateTimeOffset SentAtUtc,
    bool IsRead);
