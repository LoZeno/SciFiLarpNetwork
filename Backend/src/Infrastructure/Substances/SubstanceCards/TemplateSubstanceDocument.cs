namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

/// <summary>
/// The <c>cards.json</c> file an ingredient-card or substance-card template reads; its shape is a contract with template
/// authors.
/// </summary>
internal sealed record TemplateSubstanceDocument(
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<TemplateSubstanceCard> Cards);
