namespace SciFiLarpNetwork.Backend.Application.GameSettings;

/// <summary>The values of one section of the game settings that are in force now.</summary>
/// <param name="Version">The version a save must be based on; 0 while nothing was saved and the defaults are in force.</param>
public sealed record GameSettingsSection<TValues>(TValues Values, long Version);
