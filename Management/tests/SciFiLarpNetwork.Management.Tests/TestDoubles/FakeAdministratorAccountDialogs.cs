using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

/// <summary>Plays the user's part in each administrator account dialog through the supplied callbacks.</summary>
internal sealed class FakeAdministratorAccountDialogs : IAdministratorAccountDialogService
{
    public Func<AdministratorAccountEditorViewModel, Task> OnEditor { get; init; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; set; } = true;

    public AdministratorAccountEditorViewModel? LastEditor { get; private set; }

    public List<ConfirmationRequest> Confirmations { get; } = [];

    public Task ShowEditorAsync(AdministratorAccountEditorViewModel editor)
    {
        LastEditor = editor;
        return OnEditor(editor);
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        Confirmations.Add(request);
        return Task.FromResult(ConfirmResult);
    }
}
