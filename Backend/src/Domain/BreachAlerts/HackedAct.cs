namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>One thing a hacker did at one moment.</summary>
public sealed record HackedAct(HackedThing Thing, HackedAction Action, DateTimeOffset OccurredAtUtc);
