namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>Shows the hacking plugs screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IHackingPlugDialogService
{
    Task ShowEditorAsync(HackingPlugEditorViewModel editor);

    Task ShowCodeAsync(HackingPlugCodeViewModel code);

    Task<bool> ConfirmAsync(ConfirmationRequest request);

    /// <summary>Puts <paramref name="text"/> on the clipboard.</summary>
    Task CopyAsync(string text);
}
