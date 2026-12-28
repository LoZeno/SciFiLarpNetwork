namespace SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

/// <summary>The hacking plug cards to print and the localized texts the template prints around them.</summary>
public sealed record PlugCardDocument(PlugCardTexts Texts, IReadOnlyList<PlugCard> Cards);
