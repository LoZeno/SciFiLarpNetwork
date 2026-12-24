namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>
/// A character opened a datapad to read it (WEBFORM-17). Each opening is its own stream, so readers never compete with
/// each other or with the administrators who edit the datapad.
/// </summary>
/// <param name="CharacterSessionId">The only session that may use the opening.</param>
/// <param name="AccessCode">
/// The code typed, in its stored form; the opening works while it is the datapad's current one. <see langword="null"/>
/// when a card was scanned.
/// </param>
/// <param name="CopyId">
/// The card scanned; the opening works while the card is active (WEBFORM-18). <see langword="null"/> when the access code
/// was typed.
/// </param>
public sealed record DatapadOpened(
    Guid OpeningId,
    Guid CharacterSessionId,
    Guid CharacterId,
    Guid DatapadId,
    string? AccessCode,
    Guid? CopyId,
    DateTimeOffset OccurredAtUtc);
