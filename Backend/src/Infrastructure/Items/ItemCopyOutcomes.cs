using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items;

internal static class ItemCopyOutcomes
{
    public static ItemOutcome ToItemOutcome(this CopyOutcome outcome) =>
        outcome switch
        {
            CopyOutcome.NotFound => ItemOutcome.NotFound,
            CopyOutcome.ConcurrentChange => ItemOutcome.ConcurrentChange,
            CopyOutcome.InvalidPrintId => ItemOutcome.InvalidPrintId,
            CopyOutcome.PrintIdInUse => ItemOutcome.PrintIdInUse,
            CopyOutcome.NoSubjectsSelected => ItemOutcome.NoItemsSelected,
            CopyOutcome.InvalidCopyCount => ItemOutcome.InvalidCopyCount,
            CopyOutcome.TooManyCards => ItemOutcome.TooManyCards,
            CopyOutcome.UnknownSubjects => ItemOutcome.UnknownItems,
            CopyOutcome.NoCopiesSelected => ItemOutcome.NoCopiesSelected,
            CopyOutcome.UnknownCopies => ItemOutcome.UnknownCopies,
            CopyOutcome.UnknownProducts => ItemOutcome.UnknownProducts,
            CopyOutcome.ProductAlreadyPrinted => ItemOutcome.ProductAlreadyPrinted,
            CopyOutcome.ProductCancelled => ItemOutcome.ProductCancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
        };
}
