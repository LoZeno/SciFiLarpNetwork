using SciFiLarpNetwork.Management.Api.Media;

namespace SciFiLarpNetwork.Management.Api.Messages;

/// <param name="Media">The library media the body and the attachments use.</param>
/// <param name="SentByPlayer">Whether the sender's player sent it, rather than an administrator.</param>
/// <param name="Attachments">The copies of the files a player attached, in the order they were attached.</param>
/// <param name="EncryptionLevel">0 when the message is not encrypted.</param>
internal sealed record MessageDetailsProperties(
    Guid MessageId,
    MessageInboxProperties Sender,
    IReadOnlyList<MessageRecipientProperties> Recipients,
    string Title,
    string Body,
    DateTimeOffset SentAtUtc,
    string? SentBy,
    MessageReferenceProperties? ReplyTo,
    IReadOnlyList<MediaProperties> Media,
    bool SentByPlayer = false,
    IReadOnlyList<MessageAttachmentProperties>? Attachments = null,
    int EncryptionLevel = 0);
