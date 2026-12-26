namespace SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;

/// <summary>The owner closed the request, or its folder or file was removed.</summary>
public sealed record EncryptionRequestCancelled(Guid EncryptionRequestId, DateTimeOffset OccurredAtUtc);
