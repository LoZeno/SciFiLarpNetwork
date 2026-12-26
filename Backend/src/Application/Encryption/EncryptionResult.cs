namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <param name="Value">Set only when <paramref name="Outcome"/> is <see cref="EncryptionOutcome.Succeeded"/>.</param>
public sealed record EncryptionResult<T>(EncryptionOutcome Outcome, T? Value)
    where T : class;
