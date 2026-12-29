using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="SenderAddress">The sender's inbox as it is called now; never its character.</param>
/// <param name="SenderInboxName">The name <b>Add to contacts</b> offers.</param>
/// <param name="BodyBlocks">The body as players see it.</param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
/// <param name="LessProtectedCopy">
/// What <b>Save to Storage</b> of the message or an attachment warns about; <see langword="null"/> without a warning.
/// </param>
public sealed record ReceivedMessageProperties(
    Guid MessageId,
    string Title,
    string SenderAddress,
    string SenderInboxName,
    DateTimeOffset SentAtUtc,
    bool IsRead,
    IReadOnlyList<ContentBlockProperties> BodyBlocks,
    Guid? ReplyToMessageId,
    int EncryptionLevel,
    LessProtectedCopy? LessProtectedCopy);
