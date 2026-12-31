using SciFiLarpNetwork.Backend.Domain.BreachAlerts;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;

public sealed record FoundThing(Guid AlertId, HackedThingFinding Finding, DateTimeOffset FoundAtUtc);
