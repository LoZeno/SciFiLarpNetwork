using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Substances;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Substances;

/// <summary>Plays the user's part in each substance dialog through the supplied callbacks.</summary>
internal sealed class FakeSubstanceDialogs : ISubstanceDialogService
{
    public Func<SubstanceEditorViewModel, Task> OnSubstanceEditor { get; init; } = _ => Task.CompletedTask;

    public Func<SubstanceIngredientEditorViewModel, Task> OnIngredientEditor { get; init; } = _ => Task.CompletedTask;

    public Func<SubstanceTypeCatalogViewModel, Task> OnTypeCatalog { get; init; } = _ => Task.CompletedTask;

    public Func<SubstanceTypeEditorViewModel, Task> OnTypeEditor { get; init; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; set; } = true;

    public bool OpenPdfResult { get; init; } = true;

    /// <summary>The file the user picks; <see langword="null"/> means the user cancels the picker.</summary>
    public byte[]? PickedImage { get; set; }

    public SubstanceEditorViewModel? LastEditor { get; private set; }

    public SubstanceIngredientEditorViewModel? LastIngredientEditor { get; private set; }

    public SubstanceTypeCatalogViewModel? LastTypeCatalog { get; private set; }

    public SubstanceTypeEditorViewModel? LastTypeEditor { get; private set; }

    public ConfirmationRequest? LastConfirmation { get; private set; }

    public List<(byte[] Pdf, string FileName)> OpenedPdfs { get; } = [];

    public Task ShowSubstanceEditorAsync(SubstanceEditorViewModel editor)
    {
        LastEditor = editor;
        return OnSubstanceEditor(editor);
    }

    public Task ShowIngredientEditorAsync(SubstanceIngredientEditorViewModel editor)
    {
        LastIngredientEditor = editor;
        return OnIngredientEditor(editor);
    }

    public Task ShowTypeCatalogAsync(SubstanceTypeCatalogViewModel catalog)
    {
        LastTypeCatalog = catalog;
        return OnTypeCatalog(catalog);
    }

    public Task ShowTypeEditorAsync(SubstanceTypeEditorViewModel editor)
    {
        LastTypeEditor = editor;
        return OnTypeEditor(editor);
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        LastConfirmation = request;
        return Task.FromResult(ConfirmResult);
    }

    public Task<byte[]?> PickImageAsync() => Task.FromResult(PickedImage);

    public Task<bool> OpenPdfAsync(byte[] pdf, string fileName)
    {
        OpenedPdfs.Add((pdf, fileName));
        return Task.FromResult(OpenPdfResult);
    }
}
