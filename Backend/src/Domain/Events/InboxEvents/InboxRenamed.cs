namespace SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;

/// <param name="Name">The normalized inbox name.</param>
public sealed record InboxRenamed(Guid InboxId, string Name, DateTimeOffset OccurredAtUtc);
