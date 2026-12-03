namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>The outcome of a datapad command. <see cref="Value"/> holds the resulting state when the command succeeded.</summary>
/// <param name="UnknownIds">The requested datapads or copies that were not found, for
/// <see cref="DatapadOutcome.UnknownDatapads"/> and <see cref="DatapadOutcome.UnknownCopies"/>.</param>
public sealed record DatapadResult<T>(DatapadOutcome Outcome, T? Value, IReadOnlyList<Guid> UnknownIds)
    where T : class;
