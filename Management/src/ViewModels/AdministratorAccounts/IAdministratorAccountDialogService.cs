namespace SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

/// <summary>Shows the administrator account screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IAdministratorAccountDialogService
{
    Task ShowEditorAsync(AdministratorAccountEditorViewModel editor);

    Task<bool> ConfirmAsync(ConfirmationRequest request);
}
