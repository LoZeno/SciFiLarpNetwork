namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>A message as lists show it: without its body.</summary>
/// <param name="UndeliveredCount">How many of the recipients the message did not reach.</param>
public sealed record MessageSummary(
    Guid MessageId,
    MessageInbox Sender,
    int RecipientCount,
    int UndeliveredCount,
    string Title,
    DateTimeOffset SentAtUtc,
    Guid? ReplyToMessageId);
