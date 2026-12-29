using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Api.Datapads;
using SciFiLarpNetwork.Backend.Api.Items;
using SciFiLarpNetwork.Backend.Api.Substances;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <summary>
/// Prints the cards of workbench products with the catalog of what was made, on that catalog's card and template, with
/// the catalog's own error codes. Items, substances and new datapads never share a print.
/// </summary>
public sealed class WorkbenchProductCards(
    IWorkbenchProductService products,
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
    /// <summary>Makes one copy for each product, all of the kind of the first one, and renders their cards.</summary>
    public async Task<FileContentResult> PrintAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken) =>
        await products.FindCardKindAsync(productIds, cancellationToken) switch
        {
            CopySubjectKind.Item => await PrintItemsAsync(printId, productIds, cancellationToken),
            CopySubjectKind.Datapad => await PrintDatapadsAsync(printId, productIds, cancellationToken),
            _ => await PrintSubstancesAsync(printId, productIds, cancellationToken)
        };

    private async Task<FileContentResult> PrintItemsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var cards = ItemErrors.Unwrap(await items.PrintProductsAsync(printId, productIds, cancellationToken));
        return Pdf(await ItemCardPdf.RenderAsync(cards, itemRenderer, itemTemplates, text, cancellationToken),
            ItemCardsController.FileName);
    }

    private async Task<FileContentResult> PrintSubstancesAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var cards = SubstanceErrors.Unwrap(await substances.PrintProductsAsync(printId, productIds, cancellationToken));
        return Pdf(
            await SubstanceCardPdf.RenderAsync(
                cards, substanceRenderer, ingredientTemplates, substanceTemplates, text, cancellationToken),
            SubstanceCardsController.SubstanceFileName);
    }

    private async Task<FileContentResult> PrintDatapadsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var cards = DatapadErrors.Unwrap(await datapads.PrintProductsAsync(printId, productIds, cancellationToken));
        return Pdf(await DatapadCardPdf.RenderAsync(cards, datapadRenderer, datapadTemplates, text, cancellationToken),
            DatapadCardsController.FileName);
    }

    private static FileContentResult Pdf(byte[] content, string fileName) =>
        new(content, ItemCardsController.PdfMediaType) { FileDownloadName = fileName };
}
