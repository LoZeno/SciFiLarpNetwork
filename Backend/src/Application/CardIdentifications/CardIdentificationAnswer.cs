namespace SciFiLarpNetwork.Backend.Application.CardIdentifications;

/// <param name="Identification">Set only when <paramref name="Outcome"/> is <see cref="CardIdentificationOutcome.Succeeded"/>.</param>
public sealed record CardIdentificationAnswer(CardIdentificationOutcome Outcome, CardIdentification? Identification);
