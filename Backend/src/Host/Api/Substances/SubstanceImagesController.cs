using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <summary>
/// Serves stored substance pictures. An image id always names the same bytes, so responses may be cached for long.
/// </summary>
[ApiController]
[Route("api/v1/substance-images")]
public sealed class SubstanceImagesController(ISubstanceImageService imageService) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{imageId:guid}")]
    public async Task<IActionResult> GetImage(Guid imageId, CancellationToken cancellationToken)
    {
        var image = await imageService.GetImageAsync(imageId, cancellationToken)
                    ?? throw SubstanceErrors.ToApiException(SubstanceOutcome.NotFound);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(image.Content, image.MediaType);
    }
}
