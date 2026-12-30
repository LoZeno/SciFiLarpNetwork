namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <param name="Value">Set only when <paramref name="Outcome"/> is <see cref="EncryptionOutcome.Succeeded"/>.</param>
/// <param name="NeededLevel">Set only when <paramref name="Outcome"/> is <see cref="EncryptionOutcome.LevelTooLow"/>.</param>
public sealed record EncryptionResult<T>(EncryptionOutcome Outcome, T? Value, int? NeededLevel = null)
    where T : class;
