namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>A validated message to send. Exactly one of the recipient lists is used.</summary>
/// <param name="Title">The trimmed title.</param>
/// <param name="RecipientInboxIds">Inboxes an administrator chose, each once.</param>
/// <param name="RecipientAddresses">Well-formed addresses a player typed, trimmed, each once.</param>
/// <param name="ReplyMustHaveReachedSender">
/// Whether the reply source must have been delivered to the sender inbox: true for players, who only answer what they
/// received; administrators may answer any message.
/// </param>
internal sealed record OutgoingMessage(
    Guid MessageId,
    Guid SenderInboxId,
    IReadOnlyList<Guid> RecipientInboxIds,
    IReadOnlyList<string> RecipientAddresses,
    string Title,
    string Body,
    Guid? ReplyToMessageId,
    bool ReplyMustHaveReachedSender = false)
{
    public bool IsAddressed => RecipientAddresses.Count > 0;
}
