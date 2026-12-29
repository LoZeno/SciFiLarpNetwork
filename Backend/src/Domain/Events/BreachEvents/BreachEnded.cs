using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <param name="StartedAtUtc">When the breach started, so the hacking log can list both entries under one game day.</param>
/// <param name="OccurredAtUtc">When the breach was over, also when the server noticed later.</param>
public sealed record BreachEnded(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    string NetworkName,
    Guid DeviceId,
    HackingSessionEndReason Reason,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset OccurredAtUtc);
