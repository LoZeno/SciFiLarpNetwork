using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.CardIdentifications;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CardIdentifications;

/// <summary>
/// Identifies the item on a scanned card, for every signed-in character (WEBFORM-19), after a wait (SPEC-63). The code
/// travels in the body, so it never appears in an address.
/// </summary>
[ApiController]
[Route("api/v1/device/item-identification")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class ItemIdentificationController(ICardIdentificationService identifications, IApplicationText text)
    : ControllerBase
{
    private CardIdentificationEndpoints Endpoints => new(identifications, text, HttpContext, IdentifiableCardKind.Item);

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<SirenEntity<CardIdentificationScreenProperties>> GetScreen() => Endpoints.GetScreen();

    [HttpPost("identifications")]
    public Task<ActionResult<SirenEntity<CardIdentificationProperties>>> Start(
        [FromBody] CardIdentificationStartRequest request,
        CancellationToken cancellationToken) =>
        Endpoints.StartAsync(request, cancellationToken);

    [HttpGet("identifications/{identificationId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult<SirenEntity<CardIdentificationProperties>>> GetIdentification(
        Guid identificationId,
        CancellationToken cancellationToken) =>
        Endpoints.GetAsync(identificationId, cancellationToken);

    /// <summary>The player left the screen. It succeeds when nothing runs, so sending it again is safe.</summary>
    [HttpDelete("identifications/{identificationId:guid}")]
    public Task<IActionResult> Stop(Guid identificationId, CancellationToken cancellationToken) =>
        Endpoints.StopAsync(identificationId, cancellationToken);
}
