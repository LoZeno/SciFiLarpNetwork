using SciFiLarpNetwork.Backend.Application.Copies;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>
/// Collects the cards to print. Only <see cref="PrintAsync"/> saves anything: it creates the copies. Every request must
/// select substances of one card kind (<see cref="SubstanceCardKinds.For"/>); a mix reports
/// <see cref="SubstanceOutcome.MixedCardKinds"/>.
/// </summary>
public interface ISubstancePrintService
{
    /// <summary>The most cards one request can print.</summary>
    const int MaxCards = 200;

    /// <summary>The most copies of each substance one print can make.</summary>
    const int MaxCopiesPerSubstance = 50;

    /// <summary>The fixed QR code printed on previews; it belongs to no copy.</summary>
    const string SampleQrCode = "00000000000000000000000000000000";

    /// <summary>
    /// Creates <paramref name="copiesPerSubstance"/> new active copies of every substance, in the requested order, each
    /// with a new QR code. Sending the same <paramref name="printId"/> again with the same substances in the same order
    /// and the same count returns the cards of the copies already made; with different content it reports
    /// <see cref="SubstanceOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<SubstanceResult<SubstanceCardSet>> PrintAsync(Guid printId, IReadOnlyList<Guid> substanceIds, int copiesPerSubstance,
        CancellationToken cancellationToken = default);

    /// <summary>The cards of existing copies, in the requested order, with their own QR codes. Saves nothing.</summary>
    Task<SubstanceResult<SubstanceCardSet>> ReprintAsync(IReadOnlyList<Guid> copyIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// The cards of every copy an earlier print made, in print order. Saves nothing;
    /// <see cref="SubstanceOutcome.NotFound"/> when no print has this identifier.
    /// </summary>
    Task<SubstanceResult<SubstanceCardSet>> ReprintPrintAsync(Guid printId, CancellationToken cancellationToken = default);

    /// <summary>The cards a print would make, with <see cref="SampleQrCode"/>. Saves nothing.</summary>
    Task<SubstanceResult<SubstanceCardSet>> PreviewAsync(IReadOnlyList<Guid> substanceIds, int copiesPerSubstance,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates new active copies of each substance with its own number of copies, in the requested order, for the print list
    /// of <paramref name="larpEventId"/>, with the same limits as a print. Sending the same <paramref name="printId"/>
    /// again with the same lines and event returns the cards of the copies already made; with different content it
    /// reports <see cref="SubstanceOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<SubstanceResult<SubstanceCardSet>> PrintLinesAsync(Guid printId, IReadOnlyList<PrintLine> lines, Guid larpEventId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Prints one card for each workbench product, in the requested order, and marks the products as printed; all or
    /// nothing (WEBFORM-23). An archived substance still prints, because the player already paid for it. Sending the same
    /// <paramref name="printId"/> again with the same products returns the cards already made; with different ones it
    /// reports <see cref="SubstanceOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<SubstanceResult<SubstanceCardSet>> PrintProductsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default);

    /// <summary>The cards <see cref="PrintLinesAsync"/> would make, with <see cref="SampleQrCode"/>. Saves nothing.</summary>
    Task<SubstanceResult<SubstanceCardSet>> PreviewLinesAsync(IReadOnlyList<PrintLine> lines, CancellationToken cancellationToken = default);
}
