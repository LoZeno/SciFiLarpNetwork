namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>The sender and recipients of a message an administrator is about to send.</summary>
public sealed record DeliveryCheck(Guid SenderInboxId, IReadOnlyList<Guid> RecipientInboxIds)
{
    /// <summary>The recipients in the order they were given, each once; a null list, from a request body, counts as empty.</summary>
    public IReadOnlyList<Guid> DistinctRecipientInboxIds => [.. (RecipientInboxIds ?? []).Distinct()];
}
