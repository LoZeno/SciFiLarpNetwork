using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.CardPrints;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;
using SciFiLarpNetwork.Management.Views.CardPrints;
using SciFiLarpNetwork.Management.Views.Pdf;

namespace SciFiLarpNetwork.Management.Views.HackingPlugs;

/// <summary>Shows the hacking plugs dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowHackingPlugDialogService(Func<Window> owner) : IHackingPlugDialogService
{
    private readonly WindowPdfFiles _pdfFiles = new(owner);

    public Task ShowEditorAsync(HackingPlugEditorViewModel editor) => new HackingPlugEditorWindow(editor).ShowDialog(owner());

    public Task ShowCardPrintAsync(CardPrintViewModel editor) => new CardPrintWindow(editor).ShowDialog(owner());

    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(owner());

    public Task<bool> SavePdfAsync(Func<Task<byte[]>> print, string suggestedFileName, string fileTypeName) =>
        _pdfFiles.SaveAsync(print, suggestedFileName, fileTypeName);

    public Task<bool> PreviewPdfAsync(byte[] pdf, string fileName) => _pdfFiles.PreviewAsync(pdf, fileName);
}
