namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>
/// Tells live clients that a message was sent. It carries no title, text, or address: a client that wants the message
/// reloads it through the API, which authorizes the request and records any opening.
/// </summary>
/// <param name="RecipientIds">The characters the message reached, so a client listing one character's messages can tell whether it changed.</param>
/// <param name="RecipientInboxIds">The inboxes the message reached.</param>
/// <param name="HasUndelivered">Whether a recipient was not reached, so a client listing such messages can tell whether it changed.</param>
public sealed record MessageSentNotice(
    Guid MessageId,
    IReadOnlyList<Guid> RecipientIds,
    IReadOnlyList<Guid> RecipientInboxIds,
    bool HasUndelivered);
