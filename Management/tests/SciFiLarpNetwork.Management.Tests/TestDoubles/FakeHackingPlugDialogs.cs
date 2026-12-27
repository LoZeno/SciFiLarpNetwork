using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

/// <summary>Plays the user's part in each hacking plugs dialog through the supplied callbacks.</summary>
internal sealed class FakeHackingPlugDialogs : IHackingPlugDialogService
{
    public Func<HackingPlugEditorViewModel, Task> OnEditor { get; set; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; set; } = true;

    public HackingPlugEditorViewModel? LastEditor { get; private set; }

    public HackingPlugCodeViewModel? LastCode { get; private set; }

    public List<ConfirmationRequest> Confirmations { get; } = [];

    public List<string> Copied { get; } = [];

    public Task ShowEditorAsync(HackingPlugEditorViewModel editor)
    {
        LastEditor = editor;
        return OnEditor(editor);
    }

    public Task ShowCodeAsync(HackingPlugCodeViewModel code)
    {
        LastCode = code;
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        Confirmations.Add(request);
        return Task.FromResult(ConfirmResult);
    }

    public Task CopyAsync(string text)
    {
        Copied.Add(text);
        return Task.CompletedTask;
    }
}
