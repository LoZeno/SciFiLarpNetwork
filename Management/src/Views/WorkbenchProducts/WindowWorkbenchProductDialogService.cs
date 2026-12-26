using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;
using SciFiLarpNetwork.Management.Views.Items;

namespace SciFiLarpNetwork.Management.Views.WorkbenchProducts;

/// <summary>Shows the workbench product dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowWorkbenchProductDialogService(Func<Window> owner) : IWorkbenchProductDialogService
{
    private readonly WindowItemDialogService _files = new(owner);

    public Task ShowHandOverAsync(ProductHandOverViewModel handOver) => new ProductHandOverWindow(handOver).ShowDialog(owner());

    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(owner());

    public Task<bool> OpenPdfAsync(byte[] pdf, string fileName) => _files.OpenPdfAsync(pdf, fileName);
}
