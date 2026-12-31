namespace SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;

/// <summary>A defender noticed a breach that is going on (SPEC-70).</summary>
/// <param name="DefenderId">The character who got the alert.</param>
/// <param name="HackerName">The hacker's name at that moment, for the hacking log. No player sees it.</param>
/// <param name="EventId">The LARP event the breach happens in.</param>
/// <param name="GameDay">The hacker's game day, which tracking covers.</param>
/// <param name="DeviceId">The device the hacker is using.</param>
/// <param name="DeviceName">Its registered name. For a remote breach the defender learns it only by tracking.</param>
public sealed record BreachAlertRaised(
    Guid AlertId,
    Guid DefenderId,
    Guid BreachId,
    Guid HackerId,
    string HackerName,
    Guid NetworkId,
    Guid EventId,
    DateOnly GameDay,
    Guid DeviceId,
    string DeviceName,
    bool IsRemote,
    DateTimeOffset OccurredAtUtc);
