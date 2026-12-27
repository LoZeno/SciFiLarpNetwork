namespace SciFiLarpNetwork.Backend.Application.GameSettings;

/// <summary>
/// Reads and saves one section of the game settings (SPEC-55, SPEC-26). Each section has its own version, so saving one never
/// conflicts with another.
/// </summary>
/// <typeparam name="TValues">The section: <see cref="Domain.GameSettings.WaitTimes"/>,
/// <see cref="Domain.GameSettings.FailureUsesUpInputs"/>, <see cref="Domain.GameSettings.OpenToEveryone"/> or
/// <see cref="Domain.GameSettings.HackingSettings"/>.</typeparam>
public interface IGameSettingsService<TValues>
    where TValues : class
{
    Task<GameSettingsSection<TValues>> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces every value of the section. Saving the defaults restores them and keeps the history.</summary>
    Task<GameSettingsResult<TValues>> SaveAsync(long expectedVersion, TValues values, CancellationToken cancellationToken = default);
}
