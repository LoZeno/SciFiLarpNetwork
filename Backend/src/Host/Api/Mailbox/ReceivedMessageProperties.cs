using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="SenderAddress">The sender's inbox as it is called now; never its character.</param>
/// <param name="SenderInboxName">The name <b>Add to contacts</b> offers.</param>
/// <param name="BodyBlocks">The body as players see it.</param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
public sealed record ReceivedMessageProperties(
    Guid MessageId,
    string Title,
    string SenderAddress,
    string SenderInboxName,
    DateTimeOffset SentAtUtc,
    bool IsRead,
    IReadOnlyList<ContentBlockProperties> BodyBlocks,
    Guid? ReplyToMessageId,
    int EncryptionLevel);
