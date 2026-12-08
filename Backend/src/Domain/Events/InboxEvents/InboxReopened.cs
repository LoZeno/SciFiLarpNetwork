namespace SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;

public sealed record InboxReopened(Guid InboxId, DateTimeOffset OccurredAtUtc);
