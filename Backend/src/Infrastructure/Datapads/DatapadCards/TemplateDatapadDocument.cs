namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadCards;

/// <summary>The <c>cards.json</c> file a datapad-card template reads; its shape is a contract with template authors.</summary>
internal sealed record TemplateDatapadDocument(
    string Language,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<TemplateDatapadCard> Cards);
