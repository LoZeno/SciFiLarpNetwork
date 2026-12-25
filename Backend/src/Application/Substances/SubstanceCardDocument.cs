using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>The cards to print, of one card kind, and the localized texts the template prints around them.</summary>
/// <param name="Language">The two-letter language code of the labels.</param>
/// <param name="Labels">Localized labels, keyed by the names documented for the card kind's template.</param>
/// <param name="Roles">The localized name of every role, printed on the cards.</param>
/// <param name="UseModes">The localized name of every use mode, printed on the cards.</param>
public sealed record SubstanceCardDocument(
    SubstanceCardKind Kind,
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyDictionary<SubstanceRole, string> Roles,
    IReadOnlyDictionary<SubstanceUseMode, string> UseModes,
    IReadOnlyList<SubstanceCard> Cards);
