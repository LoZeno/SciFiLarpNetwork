using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// Planting a fake story in the breached network (SPEC-56), after a hacking challenge on the target <c>plantedStory</c>. The
/// server decides the network, the times, the difficulty and the real author.
/// </summary>
[ApiController]
[Route("api/v1/device/breach/news/planting")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireBreach]
public sealed class BreachPlantingController(
    IBreachPlantingService planting,
    IGameSettingsService<HackingSettings> hackingSettings,
    IApplicationText text) : ControllerBase
{
    private OpenBreach Breach => HttpContext.Features.GetRequiredFeature<OpenBreach>();

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<BreachPlantingProperties>>> GetPlanting(CancellationToken cancellationToken) =>
        Answer(await planting.GetAsync(Breach, cancellationToken), (await ResourcesAsync(cancellationToken)).Planting);

    /// <summary><b>Plant a story</b>: puts the story online at once.</summary>
    [HttpPost("stories")]
    public async Task<ActionResult<SirenEntity<SavedBreachStoryProperties>>> PlantStory(
        [FromBody] StoryPlantRequest request,
        CancellationToken cancellationToken) =>
        Answer(await planting.PlantAsync(Breach, request.RequestId, request.ToDraft(), cancellationToken),
            (await ResourcesAsync(cancellationToken)).Saved);

    /// <summary>Shows the body being written. Saves nothing.</summary>
    [HttpPost("body-preview")]
    public async Task<ActionResult<SirenEntity<ContentPreviewProperties>>> PreviewBody(
        [FromBody] BreachStoryBodyPreviewRequest request,
        CancellationToken cancellationToken) =>
        Answer(await planting.PreviewBodyAsync(Breach, request.Body, cancellationToken),
            (await ResourcesAsync(cancellationToken)).Preview);

    /// <summary>Settles a planting whose answer never arrived, so the client can safely go on with a new request.</summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedBreachStoryRequestProperties>>> CloseRequest(
        [FromBody] BreachStoryRequestCloseRequest request,
        CancellationToken cancellationToken) =>
        Answer(await planting.CloseRequestAsync(Breach, request.RequestId, cancellationToken),
            (await ResourcesAsync(cancellationToken)).Closed);

    private ObjectResult Answer<TValue, TProperties>(BreachStoryResult<TValue> result,
        Func<TValue, SirenEntity<TProperties>> represent)
        where TValue : class =>
        result.Value is { } value
            ? Ok(represent(value))
            : DeviceErrorResults.Create(HttpContext, BreachErrors.ToApiException(result.Outcome));

    private async Task<BreachNewsResources> ResourcesAsync(CancellationToken cancellationToken) =>
        new(text, Request.PathBase, (await hackingSettings.GetAsync(cancellationToken)).Values.ShowLevelsToHackers);
}
