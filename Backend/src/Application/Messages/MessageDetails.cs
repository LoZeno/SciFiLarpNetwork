using SciFiLarpNetwork.Backend.Application.Media;

namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <param name="Recipients">The recipients in the order they were given.</param>
/// <param name="Body">The Markdown body exactly as typed.</param>
/// <param name="SentBy">
/// The user name of the administrator who sent it, or the recorded actor when it is not a known account;
/// <see langword="null"/> when <paramref name="SentByPlayer"/>.
/// </param>
/// <param name="ReplyTo">The message this one replies to; <see langword="null"/> for a new message.</param>
/// <param name="Media">The media the body and the attachments place, each once, the body's first.</param>
/// <param name="SentByPlayer">Whether the sender's player sent it from the web client, rather than an administrator.</param>
/// <param name="Attachments">The copies of the files a player attached, in the order they were attached.</param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
public sealed record MessageDetails(
    Guid MessageId,
    MessageInbox Sender,
    IReadOnlyList<MessageRecipientDetails> Recipients,
    string Title,
    string Body,
    DateTimeOffset SentAtUtc,
    string? SentBy,
    MessageReference? ReplyTo,
    IReadOnlyList<MediaSummary> Media,
    bool SentByPlayer,
    IReadOnlyList<MessageAttachmentDetails> Attachments,
    int EncryptionLevel);
