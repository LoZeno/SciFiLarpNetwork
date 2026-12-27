using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.CardPrints;
using SciFiLarpNetwork.Management.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Views.CardPrints;
using SciFiLarpNetwork.Management.Views.Pdf;

namespace SciFiLarpNetwork.Management.Views.LarpEvents;

/// <summary>Shows the event screen's dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowLarpEventDialogService(Func<Window> owner) : ILarpEventDialogService
{
    private readonly WindowPdfFiles _pdfFiles = new(owner);

    public Task ShowEventEditorAsync(LarpEventEditorViewModel editor) =>
        new LarpEventEditorWindow(editor).ShowDialog(owner());

    public Task ShowDayEditorAsync(DayEditorViewModel editor) =>
        new DayEditorWindow(editor).ShowDialog(owner());

    public Task ShowRegistrationAsync(RegistrationEditorViewModel editor) =>
        new RegistrationWindow(editor).ShowDialog(owner());

    public Task ShowExperienceAsync(ExperienceEditorViewModel editor) =>
        new ExperienceWindow(editor).ShowDialog(owner());

    public Task ShowCloseEventAsync(CloseEventViewModel editor) =>
        new CloseEventWindow(editor).ShowDialog(owner());

    public Task ShowAccessCardPrintAsync(CardPrintViewModel editor) =>
        new CardPrintWindow(editor).ShowDialog(owner());

    /// <remarks>The confirmation can open from the close dialog, so it is owned by the active window.</remarks>
    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(_pdfFiles.ActiveWindow);

    public Task<bool> ExportPdfAsync(byte[] pdf, string suggestedFileName, string fileTypeName) =>
        SavePdfAsync(() => Task.FromResult(pdf), suggestedFileName, fileTypeName);

    public Task<bool> SavePdfAsync(Func<Task<byte[]>> print, string suggestedFileName, string fileTypeName) =>
        _pdfFiles.SaveAsync(print, suggestedFileName, fileTypeName);

    public Task<bool> PreviewPdfAsync(byte[] pdf, string fileName) => _pdfFiles.PreviewAsync(pdf, fileName);
}
