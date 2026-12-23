using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// A validated message to send: an administrator's, with <see cref="ChosenInboxIds"/>, or a player's, with
/// <see cref="PlayerRecipients"/> and its <see cref="Request"/>.
/// </summary>
/// <param name="Title">The trimmed title.</param>
/// <param name="ChosenInboxIds">Inboxes an administrator chose, each once; every one must exist.</param>
/// <param name="PlayerRecipients">The recipients as a player's client named them.</param>
/// <param name="Request">
/// A player's client request id. It is recognised before anything else is read, and saved with the message.
/// </param>
/// <param name="PlayerCharacterId">The signed-in character sending a player's message, recorded as its actor.</param>
/// <param name="AttachmentFileIds">The sender's Storage files a player attached, each once.</param>
internal sealed record OutgoingMessage(
    Guid MessageId,
    Guid SenderInboxId,
    IReadOnlyList<Guid> ChosenInboxIds,
    IReadOnlyList<PlayerRecipient> PlayerRecipients,
    string Title,
    string Body,
    Guid? ReplyToMessageId,
    ClientRequest? Request = null,
    Guid? PlayerCharacterId = null,
    IReadOnlyList<Guid>? AttachmentFileIds = null)
{
    /// <summary>A player only answers what reached their own inbox; administrators may answer any message.</summary>
    public bool IsFromPlayer => Request is not null;
}
