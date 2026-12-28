namespace SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

/// <param name="Pdf">The printed cards; <see langword="null"/> unless <see cref="Outcome"/> is
/// <see cref="PlugCardOutcome.Succeeded"/>.</param>
public sealed record PlugCardPrintResult(PlugCardOutcome Outcome, byte[]? Pdf);
