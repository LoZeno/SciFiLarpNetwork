namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>
/// A character opened a datapad to read it (WEBFORM-17). Each opening is its own stream, so readers never compete with
/// each other or with the administrators who edit the datapad.
/// </summary>
/// <param name="CharacterSessionId">The only session that may use the opening.</param>
/// <param name="AccessCode">The code typed, in its stored form; the opening works while it is the datapad's current one.</param>
public sealed record DatapadOpened(
    Guid OpeningId,
    Guid CharacterSessionId,
    Guid CharacterId,
    Guid DatapadId,
    string AccessCode,
    DateTimeOffset OccurredAtUtc);
