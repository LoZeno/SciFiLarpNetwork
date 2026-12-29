using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

internal static class DatapadCopyOutcomes
{
    public static DatapadOutcome ToDatapadOutcome(this CopyOutcome outcome) =>
        outcome switch
        {
            CopyOutcome.NotFound => DatapadOutcome.NotFound,
            CopyOutcome.ConcurrentChange => DatapadOutcome.ConcurrentChange,
            CopyOutcome.InvalidPrintId => DatapadOutcome.InvalidPrintId,
            CopyOutcome.PrintIdInUse => DatapadOutcome.PrintIdInUse,
            CopyOutcome.NoSubjectsSelected => DatapadOutcome.NoDatapadsSelected,
            CopyOutcome.InvalidCopyCount => DatapadOutcome.InvalidCopyCount,
            CopyOutcome.TooManyCards => DatapadOutcome.TooManyCards,
            CopyOutcome.UnknownSubjects => DatapadOutcome.UnknownDatapads,
            CopyOutcome.NoCopiesSelected => DatapadOutcome.NoCopiesSelected,
            CopyOutcome.UnknownCopies => DatapadOutcome.UnknownCopies,
            CopyOutcome.UnknownProducts => DatapadOutcome.UnknownProducts,
            CopyOutcome.ProductAlreadyPrinted => DatapadOutcome.ProductAlreadyPrinted,
            CopyOutcome.ProductCancelled => DatapadOutcome.ProductCancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
        };
}
