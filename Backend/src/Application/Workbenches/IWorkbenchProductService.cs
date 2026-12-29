using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <summary>
/// The products characters made, for game masters: they print the cards, hand them over for the pickup code, and cancel
/// what nobody collects (WEBFORM-23).
/// </summary>
public interface IWorkbenchProductService
{
    Task<WorkbenchProductPage> GetProductsAsync(WorkbenchProductQuery query, CancellationToken cancellationToken = default);

    Task<WorkbenchProductSummary?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default);

    /// <returns>The kind of card the first of these products that exists prints on; <see langword="null"/> when none does.</returns>
    Task<CopySubjectKind?> FindCardKindAsync(IReadOnlyList<Guid> productIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hands over a printed product for the code its player shows. The same <paramref name="requestId"/> again returns
    /// the first result.
    /// </summary>
    Task<WorkbenchProductResult> HandOverAsync(Guid administratorId, Guid requestId, Guid productId, string? pickupCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Closes a product nobody collected and deactivates its card. A datapad its print created is archived and gets a new
    /// access code (SPEC-72). The same <paramref name="requestId"/> again returns the first result.
    /// </summary>
    /// <param name="sawPrinted">Whether the administrator saw the product as printed; a product printed since they looked
    /// is not cancelled.</param>
    Task<WorkbenchProductResult> CancelAsync(Guid administratorId, Guid requestId, Guid productId, bool sawPrinted,
        CancellationToken cancellationToken = default);

    /// <summary>Closes the id of a hand-over or cancellation whose answer was lost.</summary>
    /// <returns>Whether the closed request had been carried out; if not, it never will be.</returns>
    Task<bool> CloseRequestAsync(Guid administratorId, WorkbenchProductAction action, Guid requestId,
        CancellationToken cancellationToken = default);
}
