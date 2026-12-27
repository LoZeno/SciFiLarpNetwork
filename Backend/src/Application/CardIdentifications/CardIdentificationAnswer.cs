namespace SciFiLarpNetwork.Backend.Application.CardIdentifications;

/// <param name="Identification">Set only when <paramref name="Outcome"/> is <see cref="CardIdentificationOutcome.Succeeded"/>.</param>
/// <param name="RetryAfter">How long to wait; set only for <see cref="CardIdentificationOutcome.TooManyStarts"/>.</param>
public sealed record CardIdentificationAnswer(
    CardIdentificationOutcome Outcome,
    CardIdentification? Identification,
    TimeSpan? RetryAfter = null);
