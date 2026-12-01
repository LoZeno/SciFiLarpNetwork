using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <summary>
/// Prints ingredient cards and substance cards; the substances' role picks the card. Printing creates copies and a
/// reprint duplicates valid QR codes, so both are for administrators; a preview saves nothing, so readers can preview
/// too.
/// </summary>
[ApiController]
[Route("api/v1/substance-cards")]
public sealed class SubstanceCardsController(
    ISubstancePrintService printService,
    ISubstanceCardRenderer renderer,
    IApplicationText text)
    : ControllerBase
{
    public const string PdfMediaType = "application/pdf";
    public const string IngredientFileName = "ingredient-cards.pdf";
    public const string SubstanceFileName = "substance-cards.pdf";

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("print")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> Print([FromBody] SubstancePrintRequest request, CancellationToken cancellationToken) =>
        await RenderAsync(SubstanceErrors.Unwrap(await printService.PrintAsync(
            request.PrintId, request.SubstanceIds, request.CopiesPerSubstance, cancellationToken)), cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("reprint")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> Reprint([FromBody] SubstanceReprintRequest request, CancellationToken cancellationToken) =>
        await RenderAsync(SubstanceErrors.Unwrap(await printService.ReprintAsync(request.CopyIds, cancellationToken)),
            cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("reprint-print")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> ReprintPrint([FromBody] SubstancePrintReprintRequest request,
        CancellationToken cancellationToken) =>
        await RenderAsync(SubstanceErrors.Unwrap(await printService.ReprintPrintAsync(request.PrintId, cancellationToken)),
            cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpPost("preview")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> Preview([FromBody] SubstancePreviewRequest request, CancellationToken cancellationToken) =>
        await RenderAsync(SubstanceErrors.Unwrap(await printService.PreviewAsync(
            request.SubstanceIds, request.CopiesPerSubstance, cancellationToken)), cancellationToken);

    /// <remarks>
    /// When rendering fails after a print, the copies already exist; sending the same print identifier again renders
    /// them without making more.
    /// </remarks>
    private async Task<IActionResult> RenderAsync(SubstanceCardSet cards, CancellationToken cancellationToken)
    {
        var document = new SubstanceCardDocument(
            cards.Kind,
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            SubstanceCardLabels.Localize(cards.Kind, text),
            SubstanceCardLabels.UseModes(text),
            cards.Cards);
        try
        {
            return File(await renderer.RenderAsync(document, cancellationToken), PdfMediaType,
                cards.Kind == SubstanceCardKind.Ingredient ? IngredientFileName : SubstanceFileName);
        }
        catch (CardRenderingException)
        {
            throw SubstanceErrors.RenderingFailed();
        }
    }
}
