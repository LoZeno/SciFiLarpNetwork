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
/// The stories active now on the breached network (WEBFORM-14). Reading them marks nothing as read. A story can be changed
/// after a hacking challenge on the target <c>newsStory</c>.
/// </summary>
[ApiController]
[Route("api/v1/device/breach/news")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireBreach]
public sealed class BreachNewsController(
    IBreachNewsService news,
    IBreachPlantingService planting,
    IGameSettingsService<HackingSettings> hackingSettings,
    IApplicationText text) : ControllerBase
{
    private OpenBreach Breach => HttpContext.Features.GetRequiredFeature<OpenBreach>();

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<BreachNewsProperties>>> GetNews(CancellationToken cancellationToken) =>
        await news.GetNewsAsync(Breach, cancellationToken) is { } found
            ? Ok((await ResourcesAsync(cancellationToken)).News(found,
                offersPlanting: await planting.IsOfferedAsync(Breach, cancellationToken)))
            : Refused(BreachStoryOutcome.BreachEnded);

    [HttpGet("{storyId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<BreachStoryProperties>>> GetStory(Guid storyId,
        CancellationToken cancellationToken)
    {
        var result = await news.GetStoryAsync(Breach, storyId, cancellationToken);
        return result.Value is { } story
            ? Ok((await ResourcesAsync(cancellationToken)).Story(story))
            : Refused(result.Outcome);
    }

    /// <summary><b>Change story</b>: saves the title and body the hacker wrote.</summary>
    [HttpPost("{storyId:guid}/changes")]
    public async Task<ActionResult<SirenEntity<SavedBreachStoryProperties>>> ChangeStory(
        Guid storyId,
        [FromBody] BreachStoryChangeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await news.ChangeStoryAsync(Breach, storyId, request.RequestId, request.ToChange(), cancellationToken);
        return result.Value is { } saved
            ? Ok((await ResourcesAsync(cancellationToken)).Saved(saved))
            : Refused(result.Outcome);
    }

    /// <summary>Shows the body being written. Saves nothing.</summary>
    [HttpPost("{storyId:guid}/body-preview")]
    public async Task<ActionResult<SirenEntity<ContentPreviewProperties>>> PreviewBody(
        Guid storyId,
        [FromBody] BreachStoryBodyPreviewRequest request,
        CancellationToken cancellationToken)
    {
        var result = await news.PreviewBodyAsync(Breach, storyId, request.Body, cancellationToken);
        return result.Value is { } blocks
            ? Ok((await ResourcesAsync(cancellationToken)).Preview(blocks))
            : Refused(result.Outcome);
    }

    /// <summary>Settles a change whose answer never arrived, so the client can safely go on with a new request.</summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedBreachStoryRequestProperties>>> CloseRequest(
        [FromBody] BreachStoryRequestCloseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await news.CloseRequestAsync(Breach, request.RequestId, cancellationToken);
        return result.Value is { } closed
            ? Ok((await ResourcesAsync(cancellationToken)).Closed(closed))
            : Refused(result.Outcome);
    }

    private ObjectResult Refused(BreachStoryOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, BreachErrors.ToApiException(outcome));

    private async Task<BreachNewsResources> ResourcesAsync(CancellationToken cancellationToken) =>
        new(text, Request.PathBase, (await hackingSettings.GetAsync(cancellationToken)).Values.ShowLevelsToHackers);
}
