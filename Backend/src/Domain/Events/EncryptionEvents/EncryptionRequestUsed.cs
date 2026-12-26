namespace SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;

/// <summary>The owner confirmed: the item was encrypted, or the message sent, in the same commit.</summary>
public sealed record EncryptionRequestUsed(Guid EncryptionRequestId, DateTimeOffset OccurredAtUtc);
