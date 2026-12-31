namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;

/// <summary>A defender's alert about one breach.</summary>
/// <param name="HackerDayId">What the hacker did in the network on that game day, which all its alerts share.</param>
/// <param name="OriginTargetId">What the challenge for the origin is played against; <see langword="null"/> unless the breach is
/// remote.</param>
/// <param name="IsSeen">Whether the defender closed its notice or opened it on the Computer screen, on any device.</param>
public sealed record BreachAlertDocument(
    Guid Id,
    Guid DefenderId,
    Guid BreachId,
    Guid HackerId,
    string HackerName,
    Guid NetworkId,
    Guid EventId,
    DateOnly GameDay,
    Guid HackerDayId,
    Guid? OriginTargetId,
    Guid DeviceId,
    string DeviceName,
    DateTimeOffset RaisedAtUtc,
    bool IsSeen = false)
{
    public bool IsRemote => OriginTargetId is not null;
}
