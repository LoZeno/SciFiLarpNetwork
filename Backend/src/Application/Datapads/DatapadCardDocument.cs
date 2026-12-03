namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>The datapad cards to print and the localized labels the template prints around them.</summary>
/// <param name="Language">The two-letter language code of the labels.</param>
/// <param name="Labels">Localized labels, keyed by the names documented for datapad-card templates.</param>
public sealed record DatapadCardDocument(
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<DatapadCard> Cards);
