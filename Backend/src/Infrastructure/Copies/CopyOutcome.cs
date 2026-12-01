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
    UnknownCopies
}
