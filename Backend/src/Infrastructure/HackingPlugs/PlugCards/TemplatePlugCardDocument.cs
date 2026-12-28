namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.PlugCards;

/// <summary>The <c>cards.json</c> file a plug-card template reads; its shape is a contract with template authors.</summary>
internal sealed record TemplatePlugCardDocument(
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<TemplatePlugCard> Cards);
