namespace SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

/// <param name="CopyId">The product's own card in the print.</param>
/// <param name="DatapadId">The datapad the print created for the product (SPEC-72); <see langword="null"/> for any other product.</param>
public sealed record WorkbenchProductPrinted(
    Guid ProductId,
    Guid PrintId,
    Guid CopyId,
    Guid? DatapadId,
    DateTimeOffset OccurredAtUtc);
