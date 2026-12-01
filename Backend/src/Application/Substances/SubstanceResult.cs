namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>The outcome of a substance command. <see cref="Value"/> holds the resulting state when the command succeeded.</summary>
/// <param name="UnknownIds">The requested substances or copies that were not found, for
/// <see cref="SubstanceOutcome.UnknownSubstances"/> and <see cref="SubstanceOutcome.UnknownCopies"/>.</param>
public sealed record SubstanceResult<T>(SubstanceOutcome Outcome, T? Value, IReadOnlyList<Guid> UnknownIds)
    where T : class;
