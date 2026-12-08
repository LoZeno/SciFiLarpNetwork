namespace SciFiLarpNetwork.Management.Api.Messages;

internal sealed record MessageSummaryProperties(
    Guid MessageId,
    MessageInboxProperties Sender,
    int RecipientCount,
    int UndeliveredCount,
    string Title,
    DateTimeOffset SentAtUtc,
    Guid? ReplyToMessageId);
