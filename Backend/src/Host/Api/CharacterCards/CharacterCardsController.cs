using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.CharacterCards;

/// <summary>Prints character cards. Printing changes nothing, so readers can print too.</summary>
[ApiController]
[Route("api/v1/character-cards")]
public sealed class CharacterCardsController(
    ICharacterCardService cardService,
    ICharacterCardRenderer renderer,
    [FromKeyedServices(CardTemplateKeys.Character)] ICardTemplateService<CharacterCardDocument> templates,
    IApplicationText text) : ControllerBase
{
    public const string PdfMediaType = "application/pdf";
    public const string FileName = "character-cards.pdf";

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpPost]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> PrintCharacterCards(
        [FromBody] CharacterCardsRequest request,
        CancellationToken cancellationToken)
    {
        var cards = CharacterCardErrors.Unwrap(await cardService.GetCardsAsync(request.CharacterIds, cancellationToken));
        var document = new CharacterCardDocument(
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            CharacterCardLabels.Localize(text),
            cards);
        try
        {
            var template = await templates.GetSourceAsync(cancellationToken);
            return File(await renderer.RenderAsync(document, template, cancellationToken), PdfMediaType, FileName);
        }
        catch (CardRenderingException)
        {
            throw CharacterCardErrors.RenderingFailed();
        }
    }
}
