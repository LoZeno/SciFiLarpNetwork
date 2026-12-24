namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <param name="AccessCode">The code the opening was made with, in its stored form.</param>
public sealed record DatapadOpeningDocument(
    Guid Id,
    Guid CharacterSessionId,
    Guid CharacterId,
    Guid DatapadId,
    string AccessCode,
    DateTimeOffset OpenedAtUtc);
