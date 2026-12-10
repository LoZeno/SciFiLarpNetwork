namespace SciFiLarpNetwork.Backend.Domain.Events.DeviceEvents;

public sealed record DeviceUnregistered(Guid DeviceId, DateTimeOffset OccurredAtUtc);
