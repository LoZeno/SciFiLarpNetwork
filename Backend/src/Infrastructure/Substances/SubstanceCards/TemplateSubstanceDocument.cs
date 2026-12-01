namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

/// <summary>
/// The <c>cards.json</c> file an ingredient-card or substance-card template reads; its shape is a contract with template
/// authors.
/// </summary>
/// <typeparam name="TCard">The card data of the template's kind.</typeparam>
internal sealed record TemplateSubstanceDocument<TCard>(
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<TCard> Cards);
