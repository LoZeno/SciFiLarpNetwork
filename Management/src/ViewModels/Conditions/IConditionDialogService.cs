namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <summary>Shows the condition screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IConditionDialogService
{
    Task ShowCatalogAsync(ConditionCatalogViewModel catalog);

    /// <remarks>Opened from the condition catalog dialog, so it is owned by that dialog.</remarks>
    Task ShowEditorAsync(ConditionEditorViewModel editor);

    Task ShowAssignAsync(ConditionAssignViewModel assign);

    Task<bool> ConfirmAsync(ConfirmationRequest request);
}
