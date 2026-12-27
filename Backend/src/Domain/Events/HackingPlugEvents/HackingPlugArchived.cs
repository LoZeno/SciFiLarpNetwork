namespace SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;

public sealed record HackingPlugArchived(Guid PlugId, DateTimeOffset OccurredAtUtc);
