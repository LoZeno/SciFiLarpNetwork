using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RecipientAddresses">Each address as it was given when the message was sent.</param>
/// <param name="BodyBlocks">The body as players see it.</param>
/// <param name="EncryptionLevel">The level the message was sent with; 0 without encryption.</param>
/// <param name="LessProtectedCopy">
/// What <b>Save to Storage</b> of the message or an attachment warns about; <see langword="null"/> without a warning.
/// </param>
public sealed record SentMessageDetailsProperties(
    Guid MessageId,
    string Title,
    IReadOnlyList<string> RecipientAddresses,
    DateTimeOffset SentAtUtc,
    IReadOnlyList<ContentBlockProperties> BodyBlocks,
    Guid? ReplyToMessageId,
    int EncryptionLevel,
    LessProtectedCopy? LessProtectedCopy);
