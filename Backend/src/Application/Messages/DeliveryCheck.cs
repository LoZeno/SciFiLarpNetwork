namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>The sender and recipients of a message an administrator is about to send.</summary>
public sealed record DeliveryCheck(Guid SenderInboxId, IReadOnlyList<Guid> RecipientInboxIds);
