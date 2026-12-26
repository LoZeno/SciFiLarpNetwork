using SciFiLarpNetwork.Backend.Domain.Messages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;

/// <param name="SenderCharacterId">The character of <paramref name="SenderInboxId"/>.</param>
/// <param name="Recipients">The recipients in the order they were given, each once.</param>
/// <param name="DeliveredInboxIds">The inboxes the message reached, for the inbox filter.</param>
/// <param name="DeliveredCharacterIds">The characters of <paramref name="DeliveredInboxIds"/>, for the character filter.</param>
/// <param name="HasUndelivered">Whether a recipient was not reached, for the undelivered filter.</param>
/// <param name="MediaIds">The media the body and the attachments place, each once.</param>
/// <param name="SentBy">
/// The recorded actor of the send: an administrator account identifier, or the sender's character identifier for a
/// message a player sent from the web client (WEBFORM-33).
/// </param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
public sealed record MessageDocument(
    Guid Id,
    Guid SenderInboxId,
    Guid SenderCharacterId,
    MessageRecipient[] Recipients,
    Guid[] DeliveredInboxIds,
    Guid[] DeliveredCharacterIds,
    bool HasUndelivered,
    string Title,
    string Body,
    Guid? ReplyToMessageId,
    Guid[] MediaIds,
    DateTimeOffset SentAtUtc,
    string? SentBy,
    MessageAttachment[]? Attachments = null,
    int EncryptionLevel = 0)
{
    /// <summary>The attachments; a message stored before attachments existed has none.</summary>
    public IReadOnlyList<MessageAttachment> AttachmentList => Attachments ?? [];
}
