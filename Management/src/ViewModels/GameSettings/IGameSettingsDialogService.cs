namespace SciFiLarpNetwork.Management.ViewModels.GameSettings;

/// <summary>Shows the game settings screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IGameSettingsDialogService
{
    Task<bool> ConfirmAsync(ConfirmationRequest request);
}
