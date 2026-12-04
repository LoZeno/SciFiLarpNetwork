using SciFiLarpNetwork.Management.Api.Media;

namespace SciFiLarpNetwork.Management.Api.Messages;

/// <param name="Media">The library media the body uses.</param>
internal sealed record MessageDetailsProperties(
    Guid MessageId,
    MessageCharacterProperties Sender,
    IReadOnlyList<MessageCharacterProperties> Recipients,
    string Title,
    string Body,
    DateTimeOffset SentAtUtc,
    string? SentBy,
    MessageReferenceProperties? ReplyTo,
    IReadOnlyList<MediaProperties> Media);
