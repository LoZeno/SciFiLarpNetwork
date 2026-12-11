namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <summary>The access cards to print and the localized labels the template prints around them.</summary>
/// <param name="Language">The two-letter language code of the labels.</param>
/// <param name="Labels">Localized labels, keyed by the names documented for access-card templates.</param>
public sealed record AccessCardDocument(
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<AccessCard> Cards);
