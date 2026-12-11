namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardTemplate;

/// <summary>The <c>cards.json</c> file an access-card template reads; its shape is a contract with template authors.</summary>
internal sealed record TemplateAccessCardDocument(
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<TemplateAccessCard> Cards);
