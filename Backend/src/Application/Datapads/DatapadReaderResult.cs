namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="Value">Set only when <paramref name="Outcome"/> is <see cref="DatapadReaderOutcome.Succeeded"/>.</param>
public sealed record DatapadReaderResult<T>(DatapadReaderOutcome Outcome, T? Value)
    where T : class;
