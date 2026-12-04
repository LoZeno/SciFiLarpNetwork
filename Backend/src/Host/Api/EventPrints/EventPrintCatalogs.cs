using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Api.Datapads;
using SciFiLarpNetwork.Backend.Api.Items;
using SciFiLarpNetwork.Backend.Api.Substances;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.EventPrints;

/// <summary>
/// Prints a part of an event's print list with the catalog of its group, on that catalog's card and template, with the
/// catalog's own error codes.
/// </summary>
public sealed class EventPrintCatalogs(
    IItemPrintService items,
    IItemCardRenderer itemRenderer,
    [FromKeyedServices(CardTemplateKeys.Item)] ICardTemplateService<ItemCardDocument> itemTemplates,
    ISubstancePrintService substances,
    ISubstanceCardRenderer substanceRenderer,
    [FromKeyedServices(CardTemplateKeys.Ingredient)] ICardTemplateService<SubstanceCardDocument> ingredientTemplates,
    [FromKeyedServices(CardTemplateKeys.Substance)] ICardTemplateService<SubstanceCardDocument> substanceTemplates,
    IDatapadPrintService datapads,
    IDatapadCardRenderer datapadRenderer,
    [FromKeyedServices(CardTemplateKeys.Datapad)] ICardTemplateService<DatapadCardDocument> datapadTemplates,
    IApplicationText text)
{
    /// <summary>Makes the part's copies and renders their cards; the part must carry its print identifier.</summary>
    public async Task<byte[]> PrintAsync(EventPrintPart part, CancellationToken cancellationToken)
    {
        var printId = part.PrintId ?? throw new ArgumentException("A print needs the part's print identifier.", nameof(part));
        return part.Group switch
        {
            EventPrintGroup.Items => await RenderItemsAsync(ItemErrors.Unwrap(
                await items.PrintLinesAsync(printId, part.Lines, part.EventId, cancellationToken)), cancellationToken),
            EventPrintGroup.Datapads => await RenderDatapadsAsync(DatapadErrors.Unwrap(
                await datapads.PrintLinesAsync(printId, part.Lines, part.EventId, cancellationToken)), cancellationToken),
            _ => await RenderSubstancesAsync(SubstanceErrors.Unwrap(
                await substances.PrintLinesAsync(printId, part.Lines, part.EventId, cancellationToken)), cancellationToken)
        };
    }

    public async Task<byte[]> PreviewAsync(EventPrintPart part, CancellationToken cancellationToken) =>
        part.Group switch
        {
            EventPrintGroup.Items => await RenderItemsAsync(ItemErrors.Unwrap(
                await items.PreviewLinesAsync(part.Lines, cancellationToken)), cancellationToken),
            EventPrintGroup.Datapads => await RenderDatapadsAsync(DatapadErrors.Unwrap(
                await datapads.PreviewLinesAsync(part.Lines, cancellationToken)), cancellationToken),
            _ => await RenderSubstancesAsync(SubstanceErrors.Unwrap(
                await substances.PreviewLinesAsync(part.Lines, cancellationToken)), cancellationToken)
        };

    private Task<byte[]> RenderItemsAsync(ItemCardSet cards, CancellationToken cancellationToken) =>
        ItemCardPdf.RenderAsync(cards, itemRenderer, itemTemplates, text, cancellationToken);

    private Task<byte[]> RenderSubstancesAsync(SubstanceCardSet cards, CancellationToken cancellationToken) =>
        SubstanceCardPdf.RenderAsync(cards, substanceRenderer, ingredientTemplates, substanceTemplates, text, cancellationToken);

    private Task<byte[]> RenderDatapadsAsync(IReadOnlyList<DatapadCard> cards, CancellationToken cancellationToken) =>
        DatapadCardPdf.RenderAsync(cards, datapadRenderer, datapadTemplates, text, cancellationToken);
}
