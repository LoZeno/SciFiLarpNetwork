using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <summary>Everything a network access card prints about one character at one event.</summary>
/// <param name="Validity">The character's first and last registered day of the event.</param>
/// <param name="AccessCode">The access code as printed, in groups of four, or the sample code for a preview.</param>
public sealed record AccessCard(
    int CharacterNumber,
    string? Title,
    string CharacterName,
    string EventName,
    CardValidity Validity,
    string AccessCode);
