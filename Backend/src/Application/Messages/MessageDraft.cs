namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>A message an administrator sends from one inbox to chosen inboxes.</summary>
/// <param name="MessageId">Chosen by the client before the first try, so a repeated submission is recognized.</param>
/// <param name="SenderInboxId">The inbox it is sent from; it must be open.</param>
/// <param name="RecipientInboxIds">The recipients; one listed twice is kept once.</param>
/// <param name="ReplyToMessageId">The message this one replies to, if any.</param>
public sealed record MessageDraft(
    Guid MessageId,
    Guid SenderInboxId,
    IReadOnlyList<Guid> RecipientInboxIds,
    string? Title,
    string? Body,
    Guid? ReplyToMessageId = null)
{
    /// <summary>The recipients in the order they were given, each once; a null list, from a request body, counts as empty.</summary>
    public IReadOnlyList<Guid> DistinctRecipientInboxIds => [.. (RecipientInboxIds ?? []).Distinct()];
}
