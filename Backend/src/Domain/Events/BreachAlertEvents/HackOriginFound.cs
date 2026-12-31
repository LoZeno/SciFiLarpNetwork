namespace SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;

/// <summary>A won tracking challenge told a defender which device a remote breach came from.</summary>
/// <param name="HackerName">The hacker's name when the alert was raised, for the hacking log. No player sees it.</param>
public sealed record HackOriginFound(
    Guid AlertId,
    Guid DefenderId,
    Guid NetworkId,
    Guid BreachId,
    Guid ChallengeId,
    string HackerName,
    Guid DeviceId,
    string DeviceName,
    DateTimeOffset OccurredAtUtc);
