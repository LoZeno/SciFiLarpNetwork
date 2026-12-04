using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.EventPrints;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

/// <summary>Plays the user's part in each event printing dialog through the supplied callbacks.</summary>
internal sealed class FakeEventPrintDialogs : IEventPrintDialogService
{
    public Func<EventPrintEntryEditorViewModel, Task> OnEntryEditor { get; init; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; set; } = true;

    /// <summary>The folder the user picks, or <see langword="null"/> when they cancel.</summary>
    public FakeEventPrintFolder? Folder { get; set; } = new();

    public bool PreviewResult { get; set; } = true;

    public EventPrintEntryEditorViewModel? LastEntryEditor { get; private set; }

    public List<ConfirmationRequest> Confirmations { get; } = [];

    public int FolderRequests { get; private set; }

    public List<string> Previews { get; } = [];

    public Task ShowEntryEditorAsync(EventPrintEntryEditorViewModel editor)
    {
        LastEntryEditor = editor;
        return OnEntryEditor(editor);
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        Confirmations.Add(request);
        return Task.FromResult(ConfirmResult);
    }

    public Task<IEventPrintFolder?> PickFolderAsync(string title)
    {
        FolderRequests++;
        return Task.FromResult<IEventPrintFolder?>(Folder);
    }

    public Task<bool> PreviewPdfAsync(byte[] pdf, string fileName)
    {
        Previews.Add($"{fileName}:{System.Text.Encoding.UTF8.GetString(pdf)}");
        return Task.FromResult(PreviewResult);
    }
}

/// <summary>
/// A folder that keeps saved files in memory; queued failures are thrown by the next saves, and <see cref="OnSave"/>
/// plays what the user does while a file is being saved.
/// </summary>
internal sealed class FakeEventPrintFolder : IEventPrintFolder
{
    public Dictionary<string, string> Files { get; } = [];

    public Queue<Exception> Failures { get; } = [];

    public Action<string> OnSave { get; set; } = _ => { };

    public Task SaveAsync(string fileName, byte[] pdf)
    {
        OnSave(fileName);
        if (Failures.TryDequeue(out var failure))
        {
            return Task.FromException(failure);
        }

        Files[fileName] = System.Text.Encoding.UTF8.GetString(pdf);
        return Task.CompletedTask;
    }
}
