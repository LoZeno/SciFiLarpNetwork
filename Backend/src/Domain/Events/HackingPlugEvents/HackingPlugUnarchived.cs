namespace SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;

public sealed record HackingPlugUnarchived(Guid PlugId, DateTimeOffset OccurredAtUtc);
