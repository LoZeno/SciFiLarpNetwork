using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterCards;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.AccessCards;

/// <summary>
/// Prints the network access cards of characters registered for an event. Printing makes new access codes, so only
/// administrators print; readers and administrators can preview the cards with the sample code. The printed PDF is the
/// only place a code ever appears, so responses are never cached.
/// </summary>
[ApiController]
[Route("api/v1/events/{eventId:guid}/access-cards")]
[Produces(SirenMediaTypes.Json)]
public sealed class AccessCardsController(IAccessCardPrintService accessCards, IApplicationText text) : ControllerBase
{
    public const string FileName = "access-cards.pdf";
    public const string PreviewFileName = "access-cards-preview.pdf";

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, CharacterCardsController.PdfMediaType)]
    public Task<IActionResult> PrintAccessCards(
        Guid eventId,
        [FromBody] AccessCardsRequest request,
        CancellationToken cancellationToken) =>
        RenderAsync(accessCards.PrintAsync, eventId, request, FileName, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpPost("preview")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, CharacterCardsController.PdfMediaType)]
    public Task<IActionResult> PreviewAccessCards(
        Guid eventId,
        [FromBody] AccessCardsRequest request,
        CancellationToken cancellationToken) =>
        RenderAsync(accessCards.PreviewAsync, eventId, request, PreviewFileName, cancellationToken);

    private async Task<IActionResult> RenderAsync(
        Func<AccessCardPrintRequest, CancellationToken, Task<AccessCardPrintResult>> print,
        Guid eventId,
        AccessCardsRequest request,
        string fileName,
        CancellationToken cancellationToken)
    {
        var printRequest = new AccessCardPrintRequest(
            eventId,
            request.CharacterIds,
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            AccessCardLabels.Localize(text));
        try
        {
            return File(AccessCardErrors.Unwrap(await print(printRequest, cancellationToken)),
                CharacterCardsController.PdfMediaType, fileName);
        }
        catch (CardRenderingException)
        {
            throw CharacterCardErrors.RenderingFailed();
        }
    }
}
