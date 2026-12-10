namespace SciFiLarpNetwork.Backend.Domain.Events.DeviceEvents;

/// <remarks>Holds no device secret or hash: the audit trail never carries either.</remarks>
public sealed record DeviceRegistered(
    Guid DeviceId,
    string Name,
    string NormalizedName,
    IReadOnlyList<Guid> NetworkIds,
    DateTimeOffset OccurredAtUtc);
