namespace SciFiLarpNetwork.Backend.Domain.Events.DeviceEvents;

public sealed record DeviceNetworksChanged(Guid DeviceId, IReadOnlyList<Guid> NetworkIds, DateTimeOffset OccurredAtUtc);
