using SciFiLarpNetwork.Backend.Domain.BreachAlerts;

namespace SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;

/// <summary>
/// A won tracking challenge told a defender about one thing the hacker did. All findings about a hacker's game day in a network
/// are in one stream, so two defenders never find the same.
/// </summary>
/// <param name="BreachId">The breach the alert is about.</param>
public sealed record HackedThingFound(
    Guid AlertId,
    Guid DefenderId,
    Guid NetworkId,
    Guid BreachId,
    Guid ChallengeId,
    HackedThingFinding Finding,
    DateTimeOffset OccurredAtUtc);
