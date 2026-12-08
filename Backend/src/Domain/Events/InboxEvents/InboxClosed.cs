namespace SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;

/// <summary>The inbox receives nothing more; its messages and its name are kept.</summary>
public sealed record InboxClosed(Guid InboxId, DateTimeOffset OccurredAtUtc);
