namespace SciFiLarpNetwork.Management.Api.Messages;

/// <summary>A message was sent. It carries no title or text; the screen reloads its list through the API.</summary>
/// <param name="RecipientIds">The characters the message reached.</param>
/// <param name="RecipientInboxIds">The inboxes the message reached.</param>
/// <param name="HasUndelivered">Whether a recipient was not reached.</param>
public sealed record MessageSentNotice(
    Guid MessageId,
    IReadOnlyList<Guid> RecipientIds,
    IReadOnlyList<Guid> RecipientInboxIds,
    bool HasUndelivered);
