using SciFiLarpNetwork.Backend.Domain.BreachAlerts;

namespace SciFiLarpNetwork.Backend.Api.BreachAlerts;

public sealed record BreachFindingActionProperties(HackedAction Action, DateTimeOffset LastAtUtc);
