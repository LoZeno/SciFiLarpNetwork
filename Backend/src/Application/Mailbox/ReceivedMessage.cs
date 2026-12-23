using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <param name="BodyBlocks">The body as players see it.</param>
/// <param name="ReplyToMessageId">The message this one answers, if any.</param>
public sealed record ReceivedMessage(
    Guid MessageId,
    string Title,
    MailboxSender Sender,
    DateTimeOffset SentAtUtc,
    bool IsRead,
    IReadOnlyList<ContentBlock> BodyBlocks,
    Guid? ReplyToMessageId);
