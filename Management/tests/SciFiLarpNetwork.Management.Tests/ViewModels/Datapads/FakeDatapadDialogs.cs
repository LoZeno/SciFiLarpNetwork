using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Datapads;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;

/// <summary>Plays the user's part in each datapad dialog through the supplied callbacks.</summary>
internal sealed class FakeDatapadDialogs : IDatapadDialogService
{
    public Func<DatapadEditorViewModel, Task> OnDatapadEditor { get; init; } = _ => Task.CompletedTask;

    public Func<DatapadFolderEditorViewModel, Task> OnFolderEditor { get; init; } = _ => Task.CompletedTask;

    public Func<DatapadFileEditorViewModel, Task> OnFileEditor { get; init; } = _ => Task.CompletedTask;

    public Func<MediaLibraryViewModel, Task> OnMediaLibrary { get; init; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; set; } = true;

    public bool OpenPdfResult { get; init; } = true;

    public DatapadEditorViewModel? LastDatapadEditor { get; private set; }

    public DatapadFolderEditorViewModel? LastFolderEditor { get; private set; }

    public DatapadFileEditorViewModel? LastFileEditor { get; private set; }

    public MediaLibraryViewModel? LastLibrary { get; private set; }

    public ConfirmationRequest? LastConfirmation { get; private set; }

    public List<(byte[] Pdf, string FileName)> OpenedPdfs { get; } = [];

    public Task ShowDatapadEditorAsync(DatapadEditorViewModel editor)
    {
        LastDatapadEditor = editor;
        return OnDatapadEditor(editor);
    }

    public Task ShowFolderEditorAsync(DatapadFolderEditorViewModel editor)
    {
        LastFolderEditor = editor;
        return OnFolderEditor(editor);
    }

    public Task ShowFileEditorAsync(DatapadFileEditorViewModel editor)
    {
        LastFileEditor = editor;
        return OnFileEditor(editor);
    }

    public Task ShowMediaLibraryAsync(MediaLibraryViewModel library)
    {
        LastLibrary = library;
        return OnMediaLibrary(library);
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        LastConfirmation = request;
        return Task.FromResult(ConfirmResult);
    }

    public Task<PickedMediaFile?> PickMediaFileAsync(long maximumByteCount) => Task.FromResult<PickedMediaFile?>(null);

    public Task<bool> OpenPdfAsync(byte[] pdf, string fileName)
    {
        OpenedPdfs.Add((pdf, fileName));
        return Task.FromResult(OpenPdfResult);
    }
}
