using SciFiLarpNetwork.Backend.Domain.Messages;

namespace SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;

/// <param name="SenderCharacterId">The character of <paramref name="SenderInboxId"/>.</param>
/// <param name="Recipients">The recipients in the order they were given, each once, with delivery decided at sending.</param>
/// <param name="Body">The Markdown body exactly as typed.</param>
/// <param name="ReplyToMessageId">The message this one replies to; <see langword="null"/> for a new message.</param>
/// <param name="MediaIds">
/// The media the body and the attachments place, each once, the body's first, so the in-use check covers both.
/// </param>
/// <param name="Attachments">
/// The copies of the attached Storage files; <see langword="null"/> in messages sent before attachments existed.
/// </param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
/// <param name="EncryptionRequestId">The encryption request the send used up, if any.</param>
public sealed record MessageSent(
    Guid MessageId,
    Guid SenderInboxId,
    Guid SenderCharacterId,
    IReadOnlyList<MessageRecipient> Recipients,
    string Title,
    string Body,
    Guid? ReplyToMessageId,
    IReadOnlyList<Guid> MediaIds,
    DateTimeOffset OccurredAtUtc,
    IReadOnlyList<MessageAttachment>? Attachments = null,
    int EncryptionLevel = 0,
    Guid? EncryptionRequestId = null);
