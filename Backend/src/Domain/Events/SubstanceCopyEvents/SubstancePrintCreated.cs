namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;

/// <summary>
/// Starts a print's stream, whose identifier the client chose, so a repeated print request collides with it.
/// </summary>
/// <param name="SubstanceIds">The printed substances, in print order.</param>
/// <param name="CopyIds">The new copies, substance by substance in print order.</param>
public sealed record SubstancePrintCreated(
    Guid PrintId,
    Guid[] SubstanceIds,
    int CopiesPerSubstance,
    Guid[] CopyIds,
    DateTimeOffset OccurredAtUtc);
