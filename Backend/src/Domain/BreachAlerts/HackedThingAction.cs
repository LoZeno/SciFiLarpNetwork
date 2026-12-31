namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>One kind of action a hacker did to a thing, with the last time they did it.</summary>
public sealed record HackedThingAction(HackedAction Action, DateTimeOffset LastAtUtc);
