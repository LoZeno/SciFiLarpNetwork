using SciFiLarpNetwork.Backend.Api.ContentBodies;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RecipientAddresses">Each address as it was given when the message was sent.</param>
/// <param name="BodyBlocks">The body as players see it.</param>
public sealed record SentMessageDetailsProperties(
    Guid MessageId,
    string Title,
    IReadOnlyList<string> RecipientAddresses,
    DateTimeOffset SentAtUtc,
    IReadOnlyList<ContentBlockProperties> BodyBlocks,
    Guid? ReplyToMessageId);
