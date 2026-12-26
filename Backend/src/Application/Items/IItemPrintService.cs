using SciFiLarpNetwork.Backend.Application.Copies;

namespace SciFiLarpNetwork.Backend.Application.Items;

/// <summary>Collects the cards to print. Only <see cref="PrintAsync"/> saves anything: it creates the copies.</summary>
public interface IItemPrintService
{
    /// <summary>The most cards one request can print.</summary>
    const int MaxCards = 200;

    /// <summary>The most copies of each item one print can make.</summary>
    const int MaxCopiesPerItem = 50;

    /// <summary>The fixed QR code printed on previews; it belongs to no copy.</summary>
    const string SampleQrCode = "00000000000000000000000000000000";

    /// <summary>
    /// Creates <paramref name="copiesPerItem"/> new active copies of every item, in the requested order, each with a new
    /// QR code. An item listed twice gets copies for each time it is listed. Sending the same <paramref name="printId"/>
    /// again with the same items in the same order and the same count returns the cards of the copies already made; with
    /// different content, including another order (the order sets the card order), it reports
    /// <see cref="ItemOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<ItemResult<ItemCardSet>> PrintAsync(Guid printId, IReadOnlyList<Guid> itemIds, int copiesPerItem,
        CancellationToken cancellationToken = default);

    /// <summary>The cards of existing copies, in the requested order, with their own QR codes. Saves nothing.</summary>
    Task<ItemResult<ItemCardSet>> ReprintAsync(IReadOnlyList<Guid> copyIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// The cards of every copy an earlier print made, of every item it covered, in print order. Saves nothing;
    /// <see cref="ItemOutcome.NotFound"/> when no print has this identifier.
    /// </summary>
    Task<ItemResult<ItemCardSet>> ReprintPrintAsync(Guid printId, CancellationToken cancellationToken = default);

    /// <summary>The cards a print would make, with <see cref="SampleQrCode"/>. Saves nothing.</summary>
    Task<ItemResult<ItemCardSet>> PreviewAsync(IReadOnlyList<Guid> itemIds, int copiesPerItem,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates new active copies of each item with its own number of copies, in the requested order, for the print list
    /// of <paramref name="larpEventId"/>, with the same limits as a print. Sending the same <paramref name="printId"/>
    /// again with the same lines and event returns the cards of the copies already made; with different content it
    /// reports <see cref="ItemOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<ItemResult<ItemCardSet>> PrintLinesAsync(Guid printId, IReadOnlyList<PrintLine> lines, Guid larpEventId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Prints one card for each workbench product, in the requested order, and marks the products as printed; all or
    /// nothing (WEBFORM-25). An archived item still prints, because the player already paid for it. Sending the same
    /// <paramref name="printId"/> again with the same products returns the cards already made; with different ones it
    /// reports <see cref="ItemOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<ItemResult<ItemCardSet>> PrintProductsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default);

    /// <summary>The cards <see cref="PrintLinesAsync"/> would make, with <see cref="SampleQrCode"/>. Saves nothing.</summary>
    Task<ItemResult<ItemCardSet>> PreviewLinesAsync(IReadOnlyList<PrintLine> lines, CancellationToken cancellationToken = default);
}
