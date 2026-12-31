namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;

public sealed record FoundOrigin(Guid AlertId, string DeviceName, DateTimeOffset FoundAtUtc);
