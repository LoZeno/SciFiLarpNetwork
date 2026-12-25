using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.SubstanceIdentification;

/// <summary>
/// Identifies the substance on a scanned card, for characters with Gives Chemical Identification (WEBFORM-20) or Gives
/// Toxin Identification (WEBFORM-21); the flags decide which roles a character reads. The code travels in the body, so
/// it never appears in an address.
/// </summary>
[ApiController]
[Route("api/v1/device/substance-identification")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[RequireGameFlag(GameFlag.GivesChemicalIdentification, GameFlag.GivesToxinIdentification)]
public sealed class SubstanceIdentificationController(ISubstanceIdentificationService substances, IApplicationText text)
    : ControllerBase
{
    private SubstanceIdentificationResources Resources => new(text, Request.PathBase);

    private Guid CharacterId => HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session.CharacterId;

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<SirenEntity<SubstanceIdentificationProperties>> GetIdentification() =>
        Ok(Resources.Identification());

    [HttpPost("identifications")]
    public async Task<ActionResult<SirenEntity<IdentifiedSubstanceProperties>>> Identify(
        [FromBody] SubstanceIdentificationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await substances.IdentifyAsync(CharacterId, request.Code, cancellationToken);
        return result.Substance is { } substance
            ? Ok(Resources.Identified(substance))
            : DeviceErrorResults.Create(HttpContext, SubstanceIdentificationErrors.ToApiException(result.Outcome));
    }
}
