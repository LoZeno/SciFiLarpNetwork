using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.ViewModels.Messages;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Messages;

/// <summary>Plays the user's part in the message dialog and the media library it opens.</summary>
internal sealed class FakeMessageDialogs : IMessageDialogService
{
    public Func<MessageEditorViewModel, Task> OnMessageEditor { get; init; } = _ => Task.CompletedTask;

    public Func<MediaLibraryViewModel, Task> OnMediaLibrary { get; init; } = _ => Task.CompletedTask;

    public PickedMediaFile? PickedFile { get; init; }

    public MessageEditorViewModel? LastEditor { get; private set; }

    public MediaLibraryViewModel? LastLibrary { get; private set; }

    public Task ShowMessageEditorAsync(MessageEditorViewModel editor)
    {
        LastEditor = editor;
        return OnMessageEditor(editor);
    }

    public Task ShowMediaLibraryAsync(MediaLibraryViewModel library)
    {
        LastLibrary = library;
        return OnMediaLibrary(library);
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request) => Task.FromResult(true);

    public Task<PickedMediaFile?> PickMediaFileAsync(long maximumByteCount) => Task.FromResult(PickedFile);
}
