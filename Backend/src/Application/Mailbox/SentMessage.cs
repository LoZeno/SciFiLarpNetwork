using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <param name="RecipientAddresses">Each address as it was given when the message was sent.</param>
/// <param name="BodyBlocks">The body as players see it.</param>
/// <param name="Attachments">The attached files' copies, in the order they were attached.</param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
public sealed record SentMessage(
    Guid MessageId,
    string Title,
    IReadOnlyList<string> RecipientAddresses,
    DateTimeOffset SentAtUtc,
    IReadOnlyList<ContentBlock> BodyBlocks,
    Guid? ReplyToMessageId,
    IReadOnlyList<MailboxAttachment> Attachments,
    int EncryptionLevel);
