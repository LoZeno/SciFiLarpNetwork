namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>The hacker chose the datapad that receives the copies made in the breach, or another one.</summary>
/// <param name="AccessCode">The access code it was chosen with, in its stored form.</param>
/// <param name="CopyId">The card it was chosen with, when it was scanned instead.</param>
public sealed record BreachDatapadChosen(
    Guid BreachId,
    Guid DatapadId,
    string? AccessCode,
    Guid? CopyId,
    DateTimeOffset OccurredAtUtc);
