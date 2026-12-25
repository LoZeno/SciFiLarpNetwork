using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

/// <summary>Plays the user's part in the workbench product dialogs.</summary>
internal sealed class FakeWorkbenchProductDialogs : IWorkbenchProductDialogService
{
    public Func<ProductHandOverViewModel, Task> OnHandOver { get; init; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; init; } = true;

    public bool CanOpenPdf { get; init; } = true;

    public List<byte[]> OpenedPdfs { get; } = [];

    /// <summary>Runs while a confirmation is open.</summary>
    public Func<Task> OnConfirm { get; init; } = () => Task.CompletedTask;

    public ConfirmationRequest? LastConfirmation { get; private set; }

    public ProductHandOverViewModel? LastHandOver { get; private set; }

    public Task ShowHandOverAsync(ProductHandOverViewModel handOver)
    {
        LastHandOver = handOver;
        return OnHandOver(handOver);
    }

    public async Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        LastConfirmation = request;
        await OnConfirm();
        return ConfirmResult;
    }

    public Task<bool> OpenPdfAsync(byte[] pdf, string fileName)
    {
        OpenedPdfs.Add(pdf);
        return Task.FromResult(CanOpenPdf);
    }
}
