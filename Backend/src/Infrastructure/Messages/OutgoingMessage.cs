namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>A validated message to send. Exactly one of the recipient lists is used.</summary>
/// <param name="Title">The trimmed title.</param>
/// <param name="RecipientInboxIds">Inboxes an administrator chose, each once.</param>
/// <param name="RecipientAddresses">Well-formed addresses a player typed, trimmed, each once.</param>
internal sealed record OutgoingMessage(
    Guid MessageId,
    Guid SenderInboxId,
    IReadOnlyList<Guid> RecipientInboxIds,
    IReadOnlyList<string> RecipientAddresses,
    string Title,
    string Body,
    Guid? ReplyToMessageId)
{
    public bool IsAddressed => RecipientAddresses.Count > 0;
}
