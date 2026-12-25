namespace SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

/// <param name="CopyId">The product's own card in the print.</param>
public sealed record WorkbenchProductPrinted(Guid ProductId, Guid PrintId, Guid CopyId, DateTimeOffset OccurredAtUtc);
