using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.CardPrints;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

/// <summary>Plays the user's part in each hacking plugs dialog through the supplied callbacks.</summary>
internal sealed class FakeHackingPlugDialogs : IHackingPlugDialogService
{
    public Func<HackingPlugEditorViewModel, Task> OnEditor { get; set; } = _ => Task.CompletedTask;

    public Func<CardPrintViewModel, Task> OnCardPrint { get; set; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; set; } = true;

    /// <summary>Whether the user picks a file for the PDF.</summary>
    public bool PicksFile { get; set; } = true;

    public bool PreviewResult { get; set; } = true;

    /// <summary>Thrown before the print, as a locked file would.</summary>
    public Exception? SaveFailureBeforePrint { get; set; }

    /// <summary>Thrown after the print, as a failed write would.</summary>
    public Exception? SaveFailureAfterPrint { get; set; }

    public HackingPlugEditorViewModel? LastEditor { get; private set; }

    public CardPrintViewModel? LastCardPrint { get; private set; }

    public (string FileName, byte[] Pdf)? LastSaved { get; private set; }

    public (string FileName, byte[] Pdf)? LastPreviewed { get; private set; }

    public List<ConfirmationRequest> Confirmations { get; } = [];

    public Task ShowEditorAsync(HackingPlugEditorViewModel editor)
    {
        LastEditor = editor;
        return OnEditor(editor);
    }

    public Task ShowCardPrintAsync(CardPrintViewModel editor)
    {
        LastCardPrint = editor;
        return OnCardPrint(editor);
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        Confirmations.Add(request);
        return Task.FromResult(ConfirmResult);
    }

    public async Task<bool> SavePdfAsync(Func<Task<byte[]>> print, string suggestedFileName, string fileTypeName)
    {
        if (!PicksFile)
        {
            return false;
        }

        if (SaveFailureBeforePrint is { } locked)
        {
            throw locked;
        }

        var pdf = await print();
        if (SaveFailureAfterPrint is { } unwritable)
        {
            throw unwritable;
        }

        LastSaved = (suggestedFileName, pdf);
        return true;
    }

    public Task<bool> PreviewPdfAsync(byte[] pdf, string fileName)
    {
        LastPreviewed = (fileName, pdf);
        return Task.FromResult(PreviewResult);
    }
}
