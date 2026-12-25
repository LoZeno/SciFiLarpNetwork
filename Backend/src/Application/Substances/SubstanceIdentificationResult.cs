namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <param name="Substance">Set only when <paramref name="Outcome"/> is <see cref="SubstanceIdentificationOutcome.Succeeded"/>.</param>
public sealed record SubstanceIdentificationResult(SubstanceIdentificationOutcome Outcome, IdentifiedSubstance? Substance);
