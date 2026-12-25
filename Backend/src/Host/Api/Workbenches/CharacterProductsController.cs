using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <summary>
/// The signed-in character's products from every workbench. It needs no workbench access, so a player who lost it can
/// still show the pickup code.
/// </summary>
[ApiController]
[Route("api/v1/device/workbench-products")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class CharacterProductsController(ICharacterProductService products, IApplicationText text) : ControllerBase
{
    /// <param name="all">Lists handed-over and cancelled products too.</param>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<CharacterProductCollectionProperties>>> GetProducts(
        [FromQuery] bool all = false,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var characterId = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session.CharacterId;
        return Ok(new CharacterProductResources(text, Request.PathBase)
            .Products(await products.GetProductsAsync(characterId, all, page, cancellationToken), all));
    }
}
