using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <summary>
/// Prints datapad cards. Printing creates copies and a reprint duplicates valid QR codes, so both are for administrators;
/// a preview saves nothing, so readers can preview too.
/// </summary>
[ApiController]
[Route("api/v1/datapad-cards")]
public sealed class DatapadCardsController(
    IDatapadPrintService printService,
    IDatapadCardRenderer renderer,
    [FromKeyedServices(CardTemplateKeys.Datapad)] ICardTemplateService<DatapadCardDocument> templates,
    IApplicationText text)
    : ControllerBase
{
    public const string PdfMediaType = "application/pdf";
    public const string FileName = "datapad-cards.pdf";

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("print")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> Print([FromBody] DatapadPrintRequest request, CancellationToken cancellationToken) =>
        await RenderAsync(DatapadErrors.Unwrap(await printService.PrintAsync(
            request.PrintId, request.DatapadIds, request.CopiesPerDatapad, cancellationToken)), cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("reprint")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> Reprint([FromBody] DatapadReprintRequest request, CancellationToken cancellationToken) =>
        await RenderAsync(DatapadErrors.Unwrap(await printService.ReprintAsync(request.CopyIds, cancellationToken)),
            cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("reprint-print")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> ReprintPrint([FromBody] DatapadPrintReprintRequest request,
        CancellationToken cancellationToken) =>
        await RenderAsync(DatapadErrors.Unwrap(await printService.ReprintPrintAsync(request.PrintId, cancellationToken)),
            cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpPost("preview")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> Preview([FromBody] DatapadPreviewRequest request, CancellationToken cancellationToken) =>
        await RenderAsync(DatapadErrors.Unwrap(await printService.PreviewAsync(
            request.DatapadIds, request.CopiesPerDatapad, cancellationToken)), cancellationToken);

    /// <remarks>
    /// When rendering fails after a print, the copies already exist; sending the same print identifier again renders
    /// them without making more.
    /// </remarks>
    private async Task<IActionResult> RenderAsync(IReadOnlyList<DatapadCard> cards, CancellationToken cancellationToken)
    {
        var document = new DatapadCardDocument(
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            DatapadCardLabels.Localize(text),
            cards);
        try
        {
            var template = await templates.GetSourceAsync(cancellationToken);
            return File(await renderer.RenderAsync(document, template, cancellationToken), PdfMediaType, FileName);
        }
        catch (CardRenderingException)
        {
            throw DatapadErrors.RenderingFailed();
        }
    }
}
