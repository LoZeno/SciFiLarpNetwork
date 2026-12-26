using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

internal static class SubstanceCopyOutcomes
{
    public static SubstanceOutcome ToSubstanceOutcome(this CopyOutcome outcome) =>
        outcome switch
        {
            CopyOutcome.NotFound => SubstanceOutcome.NotFound,
            CopyOutcome.ConcurrentChange => SubstanceOutcome.ConcurrentChange,
            CopyOutcome.InvalidPrintId => SubstanceOutcome.InvalidPrintId,
            CopyOutcome.PrintIdInUse => SubstanceOutcome.PrintIdInUse,
            CopyOutcome.NoSubjectsSelected => SubstanceOutcome.NoSubstancesSelected,
            CopyOutcome.InvalidCopyCount => SubstanceOutcome.InvalidCopyCount,
            CopyOutcome.TooManyCards => SubstanceOutcome.TooManyCards,
            CopyOutcome.UnknownSubjects => SubstanceOutcome.UnknownSubstances,
            CopyOutcome.NoCopiesSelected => SubstanceOutcome.NoCopiesSelected,
            CopyOutcome.UnknownCopies => SubstanceOutcome.UnknownCopies,
            CopyOutcome.UnknownProducts => SubstanceOutcome.UnknownProducts,
            CopyOutcome.ProductAlreadyPrinted => SubstanceOutcome.ProductAlreadyPrinted,
            CopyOutcome.ProductCancelled => SubstanceOutcome.ProductCancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
        };
}
