namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>The cards of a print, reprint or preview, in print order. Every card of a set uses the same card kind.</summary>
public sealed record SubstanceCardSet(SubstanceCardKind Kind, IReadOnlyList<SubstanceCard> Cards);
