namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <param name="Value">Set only when <paramref name="Outcome"/> is <see cref="StorageOutcome.Succeeded"/>.</param>
public sealed record StorageResult<T>(StorageOutcome Outcome, T? Value)
    where T : class;
