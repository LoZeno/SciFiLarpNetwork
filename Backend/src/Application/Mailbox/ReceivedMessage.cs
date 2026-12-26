using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <param name="BodyBlocks">The body as players see it.</param>
/// <param name="Attachments">The attached files' copies, in the order they were attached.</param>
/// <param name="ReplyToMessageId">The message this one answers, if any.</param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
public sealed record ReceivedMessage(
    Guid MessageId,
    string Title,
    MailboxSender Sender,
    DateTimeOffset SentAtUtc,
    bool IsRead,
    IReadOnlyList<ContentBlock> BodyBlocks,
    Guid? ReplyToMessageId,
    IReadOnlyList<MailboxAttachment> Attachments,
    int EncryptionLevel);
