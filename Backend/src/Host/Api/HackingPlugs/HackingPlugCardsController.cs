using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterCards;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <summary>
/// Prints the cards of hacking plugs. Printing makes new codes, so only administrators print; readers can preview the cards
/// with the sample code. The printed PDF is the only place a code ever appears, so responses are never cached.
/// </summary>
[ApiController]
[Route("api/v1/hacking-plugs/cards")]
[Produces(SirenMediaTypes.Json)]
public sealed class HackingPlugCardsController(IPlugCardPrintService cards, IApplicationText text) : ControllerBase
{
    public const string FileName = "plug-cards.pdf";
    public const string PreviewFileName = "plug-cards-preview.pdf";

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, CharacterCardsController.PdfMediaType)]
    public Task<IActionResult> PrintCards([FromBody] HackingPlugCardsRequest request, CancellationToken cancellationToken) =>
        RenderAsync(cards.PrintAsync, request, FileName, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpPost("preview")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, CharacterCardsController.PdfMediaType)]
    public Task<IActionResult> PreviewCards([FromBody] HackingPlugCardsRequest request, CancellationToken cancellationToken) =>
        RenderAsync(cards.PreviewAsync, request, PreviewFileName, cancellationToken);

    private async Task<IActionResult> RenderAsync(
        Func<IReadOnlyList<Guid>, PlugCardTexts, CancellationToken, Task<PlugCardPrintResult>> print,
        HackingPlugCardsRequest request,
        string fileName,
        CancellationToken cancellationToken)
    {
        try
        {
            return File(
                HackingPlugCardErrors.Unwrap(await print(request.PlugIds, HackingPlugCardLabels.Localize(text), cancellationToken)),
                CharacterCardsController.PdfMediaType, fileName);
        }
        catch (CardRenderingException)
        {
            throw CharacterCardErrors.RenderingFailed();
        }
    }
}
