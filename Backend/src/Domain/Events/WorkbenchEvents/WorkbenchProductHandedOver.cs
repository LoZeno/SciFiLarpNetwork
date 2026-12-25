namespace SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

public sealed record WorkbenchProductHandedOver(Guid ProductId, DateTimeOffset OccurredAtUtc);
