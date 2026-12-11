namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <param name="CharacterIds">The characters to print, in print order; a repeated identifier is printed once.</param>
/// <param name="Language">The two-letter language code of the labels.</param>
/// <param name="Labels">Localized labels, keyed by the names documented for access-card templates.</param>
public sealed record AccessCardPrintRequest(
    Guid EventId,
    IReadOnlyList<Guid> CharacterIds,
    string Language,
    IReadOnlyDictionary<string, string> Labels);
