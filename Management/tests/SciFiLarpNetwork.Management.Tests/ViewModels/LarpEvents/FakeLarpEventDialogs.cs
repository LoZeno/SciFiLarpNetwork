using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.CardPrints;
using SciFiLarpNetwork.Management.ViewModels.LarpEvents;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;

/// <summary>Plays the user's part in each event dialog.</summary>
internal sealed class FakeLarpEventDialogs : ILarpEventDialogService
{
    public Func<LarpEventEditorViewModel, Task> OnEventEditor { get; init; } = _ => Task.CompletedTask;

    public Func<DayEditorViewModel, Task> OnDayEditor { get; init; } = _ => Task.CompletedTask;

    public Func<RegistrationEditorViewModel, Task> OnRegistration { get; init; } = _ => Task.CompletedTask;

    public Func<ExperienceEditorViewModel, Task> OnExperience { get; init; } = _ => Task.CompletedTask;

    public Func<CloseEventViewModel, Task> OnCloseEvent { get; init; } = _ => Task.CompletedTask;

    public Func<CardPrintViewModel, Task> OnAccessCardPrint { get; init; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; init; } = true;

    public bool ExportResult { get; init; } = true;

    public bool PreviewResult { get; init; } = true;

    public ConfirmationRequest? LastConfirmation { get; private set; }

    /// <summary>Thrown by <see cref="SavePdfAsync"/> before printing, as a locked file would.</summary>
    public Exception? SaveFailureBeforePrint { get; init; }

    /// <summary>Delays <see cref="SavePdfAsync"/> after printing until the task ends.</summary>
    public Task SaveDelay { get; init; } = Task.CompletedTask;

    /// <summary>Thrown by <see cref="SavePdfAsync"/> after printing, as a failed write would.</summary>
    public Exception? SaveFailureAfterPrint { get; init; }

    public byte[]? LastExportedPdf { get; private set; }

    public string? LastExportedFileName { get; private set; }

    public byte[]? LastPreviewedPdf { get; private set; }

    public Task ShowEventEditorAsync(LarpEventEditorViewModel editor) => OnEventEditor(editor);

    public Task ShowDayEditorAsync(DayEditorViewModel editor) => OnDayEditor(editor);

    public Task ShowRegistrationAsync(RegistrationEditorViewModel editor) => OnRegistration(editor);

    public Task ShowExperienceAsync(ExperienceEditorViewModel editor) => OnExperience(editor);

    public Task ShowCloseEventAsync(CloseEventViewModel editor) => OnCloseEvent(editor);

    public Task ShowAccessCardPrintAsync(CardPrintViewModel editor) => OnAccessCardPrint(editor);

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        LastConfirmation = request;
        return Task.FromResult(ConfirmResult);
    }

    public Task<bool> ExportPdfAsync(byte[] pdf, string suggestedFileName, string fileTypeName)
    {
        LastExportedPdf = pdf;
        LastExportedFileName = suggestedFileName;
        return Task.FromResult(ExportResult);
    }

    /// <summary>Prints only when <see cref="ExportResult"/> says the user picked a file.</summary>
    public async Task<bool> SavePdfAsync(Func<Task<byte[]>> print, string suggestedFileName, string fileTypeName)
    {
        if (!ExportResult)
        {
            return false;
        }

        if (SaveFailureBeforePrint is { } locked)
        {
            throw locked;
        }

        var pdf = await print();
        await SaveDelay;
        if (SaveFailureAfterPrint is { } unwritable)
        {
            throw unwritable;
        }

        LastExportedPdf = pdf;
        LastExportedFileName = suggestedFileName;
        return true;
    }

    public Task<bool> PreviewPdfAsync(byte[] pdf, string fileName)
    {
        LastPreviewedPdf = pdf;
        return Task.FromResult(PreviewResult);
    }
}
