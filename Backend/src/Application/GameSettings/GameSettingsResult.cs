namespace SciFiLarpNetwork.Backend.Application.GameSettings;

/// <param name="Value">The section after the save, when the outcome is <see cref="GameSettingsOutcome.Succeeded"/>.</param>
public sealed record GameSettingsResult<TValues>(GameSettingsOutcome Outcome, GameSettingsSection<TValues>? Value);
