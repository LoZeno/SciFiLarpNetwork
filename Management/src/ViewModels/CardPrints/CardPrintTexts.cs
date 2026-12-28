namespace SciFiLarpNetwork.Management.ViewModels.CardPrints;

/// <summary>The translation keys of one kind of card in the print dialog.</summary>
/// <param name="FileLocked">The chosen file cannot be written, and no code changed.</param>
/// <param name="NotWritten">The codes changed, but the PDF could not be saved.</param>
/// <param name="MayHaveChanged">The answer was lost or was an unexplained server error, so the codes may have changed.</param>
internal sealed record CardPrintTexts(
    string Title,
    string Warning,
    string ToggleAll,
    string NothingSelected,
    string FileLocked,
    string NotWritten,
    string MayHaveChanged);
