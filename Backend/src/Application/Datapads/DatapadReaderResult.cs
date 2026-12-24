namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="Value">Set only when <paramref name="Outcome"/> is <see cref="DatapadReaderOutcome.Succeeded"/>.</param>
/// <param name="RetryAfter">How long to wait; set only for <see cref="DatapadReaderOutcome.TooManyAttempts"/>.</param>
public sealed record DatapadReaderResult<T>(DatapadReaderOutcome Outcome, T? Value, TimeSpan? RetryAfter = null)
    where T : class;
