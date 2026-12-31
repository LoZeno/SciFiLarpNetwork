using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>
/// The hacker read a file or message once more in the same breach. Tracking tells the last time (SPEC-70); the hacking log
/// keeps only the first.
/// </summary>
public sealed record BreachItemOpenedAgain(Guid BreachId, BreachedItem Item, DateTimeOffset OccurredAtUtc);
