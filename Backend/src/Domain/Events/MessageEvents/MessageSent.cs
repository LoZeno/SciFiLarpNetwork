using SciFiLarpNetwork.Backend.Domain.Messages;

namespace SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;

/// <param name="SenderCharacterId">The character of <paramref name="SenderInboxId"/>.</param>
/// <param name="Recipients">The recipients in the order they were given, each once, with delivery decided at sending.</param>
/// <param name="Body">The Markdown body exactly as typed.</param>
/// <param name="ReplyToMessageId">The message this one replies to; <see langword="null"/> for a new message.</param>
/// <param name="MediaIds">The media the body places, each once, in the order the body places them.</param>
public sealed record MessageSent(
    Guid MessageId,
    Guid SenderInboxId,
    Guid SenderCharacterId,
    IReadOnlyList<MessageRecipient> Recipients,
    string Title,
    string Body,
    Guid? ReplyToMessageId,
    IReadOnlyList<Guid> MediaIds,
    DateTimeOffset OccurredAtUtc);
