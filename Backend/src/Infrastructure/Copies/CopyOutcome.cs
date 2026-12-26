namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>Why a shared copy or print step refused; each catalog maps it to its own outcome.</summary>
internal enum CopyOutcome
{
    NotFound,
    ConcurrentChange,
    InvalidPrintId,
    PrintIdInUse,
    NoSubjectsSelected,
    InvalidCopyCount,
    TooManyCards,
    UnknownSubjects,
    NoCopiesSelected,
    UnknownCopies,

    /// <summary>A workbench product of the print does not exist, or is not of the catalog's kind.</summary>
    UnknownProducts,
    ProductAlreadyPrinted,
    ProductCancelled
}
