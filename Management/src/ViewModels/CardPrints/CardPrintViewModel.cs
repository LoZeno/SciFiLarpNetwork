using System.Collections.ObjectModel;
using System.Net;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.CardPrints;

/// <summary>
/// The print dialog of cards that get a new code with every print: what can be printed, with ticks, and a warning that
/// the cards printed before stop working. Printing asks where to save the PDF before any code changes.
/// </summary>
public sealed class CardPrintViewModel : CatalogEditorViewModel
{
    /// <summary>The server's failures that say no code changed.</summary>
    private static readonly HashSet<string> NothingChangedCodes =
        ["errors.cardRenderingFailed", "errors.accessCardsNotSaved", "errors.plugCardsNotSaved"];

    private readonly CardPrintTexts _texts;
    private readonly Func<CardPrintViewModel, Task<bool>> _submit;
    private Task<bool>? _print;

    internal CardPrintViewModel(
        IManagementLocalizer localizer,
        string locale,
        CardPrintTexts texts,
        IEnumerable<CardPrintChoice> choices,
        Func<CardPrintViewModel, Task<bool>> submit)
        : base(localizer, locale, texts.Title)
    {
        _texts = texts;
        _submit = submit;
        Choices = [.. choices];
        ToggleAllCommand = new DelegateCommand(ToggleAll);
    }

    public ObservableCollection<CardPrintChoice> Choices { get; }

    public DelegateCommand ToggleAllCommand { get; }

    public string Warning => Translate(_texts.Warning);

    public string ToggleAllLabel => Translate(_texts.ToggleAll);

    public string PrintLabel => Translate("events.print");

    public IReadOnlyList<Guid> SelectedIds => [.. Choices.Where(choice => choice.IsSelected).Select(choice => choice.Id)];

    /// <summary>
    /// Saves the PDF that <paramref name="print"/> makes. A file that cannot be written fails before the print when it
    /// is locked, so no code changes; a failure after the print means the codes were already replaced, which the message
    /// says. A lost connection, a timeout or an unexplained server error may come after the server saved the new codes, so
    /// its message says the old cards may no longer work.
    /// </summary>
    /// <param name="savePdf">Asks where to save the PDF, then makes and saves it; false when the user cancels.</param>
    internal async Task<bool> SavePdfAsync(Func<Func<Task<byte[]>>, Task<bool>> savePdf, Func<Task<byte[]>> print)
    {
        var isPrinted = false;
        try
        {
            return await savePdf(async () =>
            {
                var pdf = await print();
                isPrinted = true;
                return pdf;
            });
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = Translate(isPrinted ? _texts.NotWritten : _texts.FileLocked);
            return false;
        }
        catch (Exception failure) when (IsUnanswered(failure))
        {
            ErrorMessage = Translate(_texts.MayHaveChanged);
            return false;
        }
    }

    /// <summary>Waits for a print that still runs, because the window can be closed during it.</summary>
    /// <returns>Whether the cards were saved, and the error that the closed window could not show.</returns>
    internal async Task<(bool IsSaved, string? UnseenError)> FinishAsync()
    {
        if (_print is not { } print)
        {
            return (false, null);
        }

        var isClosedEarly = !print.IsCompleted;
        var isSaved = await print;
        return (isSaved, isClosedEarly && !isSaved ? ErrorMessage : null);
    }

    private static bool IsUnanswered(Exception failure) =>
        failure is HttpRequestException or TaskCanceledException
        || (failure is ManagementApiException { StatusCode: >= HttpStatusCode.InternalServerError } refusal
            && !NothingChangedCodes.Contains(refusal.ErrorCode));

    private protected override async Task<bool> SubmitAsync()
    {
        if (SelectedIds.Count == 0)
        {
            ErrorMessage = Translate(_texts.NothingSelected);
            return false;
        }

        _print = _submit(this);
        return await _print;
    }

    /// <summary>Ticks every choice when any is clear; otherwise clears them all.</summary>
    private void ToggleAll()
    {
        var tick = Choices.Any(choice => !choice.IsSelected);
        foreach (var choice in Choices)
        {
            choice.IsSelected = tick;
        }
    }
}
