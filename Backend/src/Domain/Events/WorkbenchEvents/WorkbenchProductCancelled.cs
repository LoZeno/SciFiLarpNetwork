namespace SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

/// <summary>An administrator closed a product nobody collected. The cards it was made from stay used up.</summary>
public sealed record WorkbenchProductCancelled(Guid ProductId, DateTimeOffset OccurredAtUtc);
