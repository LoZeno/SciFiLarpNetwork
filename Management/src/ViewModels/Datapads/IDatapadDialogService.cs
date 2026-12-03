using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <summary>Shows the datapad screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IDatapadDialogService : IMediaDialogService
{
    Task ShowDatapadEditorAsync(DatapadEditorViewModel editor);

    Task ShowFolderEditorAsync(DatapadFolderEditorViewModel editor);

    Task ShowFileEditorAsync(DatapadFileEditorViewModel editor);

    /// <summary>Opens the PDF in the computer's default PDF viewer.</summary>
    /// <returns><see langword="false"/> when no viewer could open it.</returns>
    Task<bool> OpenPdfAsync(byte[] pdf, string fileName);
}
