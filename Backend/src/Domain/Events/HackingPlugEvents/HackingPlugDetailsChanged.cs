using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;

/// <param name="RemainingUses"><see langword="null"/> for a permanent plug.</param>
public sealed record HackingPlugDetailsChanged(
    Guid PlugId,
    string Name,
    string NormalizedName,
    PlugPower Power,
    PlugUsageMode UsageMode,
    int? RemainingUses,
    DateTimeOffset OccurredAtUtc);
