namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>What the defenders' rolls and tracking need to know of a breach, as it was when the breach started (SPEC-70).</summary>
/// <param name="EventId">The LARP event the hacker is registered for on <paramref name="GameDay"/>.</param>
/// <param name="HackerLevel">The hacker's hacking level.</param>
/// <param name="DeviceName">The registered name of the hacker's device.</param>
/// <param name="AlertIntervalMinutes">In force for the whole breach, also when the setting changes during it.</param>
/// <param name="AlertChancePerLevel">In force for the whole breach, also when the setting changes during it.</param>
/// <param name="IsRemote">Whether the hacker came through a bridge (SPEC-50) and not at a terminal of the network.</param>
public sealed record BreachWatch(
    Guid EventId,
    DateOnly GameDay,
    int HackerLevel,
    string DeviceName,
    int AlertIntervalMinutes,
    int AlertChancePerLevel,
    bool IsRemote);
