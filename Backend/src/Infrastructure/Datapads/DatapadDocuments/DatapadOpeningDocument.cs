namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <param name="AccessCode">The access code the opening was made with, in its stored form.</param>
/// <param name="CopyId">The card the opening was made with, when it was scanned instead.</param>
public sealed record DatapadOpeningDocument(
    Guid Id,
    Guid CharacterSessionId,
    Guid CharacterId,
    Guid DatapadId,
    string? AccessCode,
    Guid? CopyId,
    DateTimeOffset OpenedAtUtc);
