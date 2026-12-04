using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

/// <summary>Plays the user's part in each condition dialog through the supplied callbacks.</summary>
internal sealed class FakeConditionDialogs : IConditionDialogService
{
    public Func<ConditionCatalogViewModel, Task> OnCatalog { get; init; } = _ => Task.CompletedTask;

    public Func<ConditionEditorViewModel, Task> OnEditor { get; init; } = _ => Task.CompletedTask;

    public Func<ConditionAssignViewModel, Task> OnAssign { get; init; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; set; } = true;

    public ConditionCatalogViewModel? LastCatalog { get; private set; }

    public ConditionEditorViewModel? LastEditor { get; private set; }

    public ConditionAssignViewModel? LastAssign { get; private set; }

    public List<ConfirmationRequest> Confirmations { get; } = [];

    public Task ShowCatalogAsync(ConditionCatalogViewModel catalog)
    {
        LastCatalog = catalog;
        return OnCatalog(catalog);
    }

    public Task ShowEditorAsync(ConditionEditorViewModel editor)
    {
        LastEditor = editor;
        return OnEditor(editor);
    }

    public Task ShowAssignAsync(ConditionAssignViewModel assign)
    {
        LastAssign = assign;
        return OnAssign(assign);
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        Confirmations.Add(request);
        return Task.FromResult(ConfirmResult);
    }
}
