namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>What one won tracking challenge tells: a thing, and all that was done to it in the tracked span.</summary>
/// <param name="Actions">Each kind of action once, in the order of their last times.</param>
public sealed record HackedThingFinding(HackedThing Thing, HackedThingAction[] Actions);
