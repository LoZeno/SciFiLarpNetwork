using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.DatapadReaders;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.Media;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>The breached network, as the hacker sees it (SPEC-68).</summary>
[ApiController]
[Route("api/v1/device/breach")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireBreach]
public sealed class BreachController(
    IBreachDatapadService datapads,
    IBreachCopyService copies,
    IBreachMediaService media,
    INetworkBackgroundImageService backgroundImages,
    IApplicationText text) : ControllerBase
{
    private BreachResources Resources => new(text, Request.PathBase);

    private CurrentHackingSession Current => HttpContext.Features.GetRequiredFeature<CurrentHackingSession>();

    private OpenBreach Breach => HttpContext.Features.GetRequiredFeature<OpenBreach>();

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<BreachProperties>>> GetBreach(CancellationToken cancellationToken) =>
        Ok(Resources.Breach(Current.Session, Current.Network, await datapads.FindChosenAsync(Breach, cancellationToken)));

    /// <summary>The background of the breached network, for a remote breach: its device may not open the network.</summary>
    [HttpGet("background-image")]
    public Task<IActionResult> GetBackgroundImage(CancellationToken cancellationToken) =>
        backgroundImages.ServeAsync(this, Current.Network, cancellationToken);

    /// <summary>Chooses the datapad that takes the copies, by the code of WEBFORM-17, or changes it.</summary>
    [HttpPost("datapad")]
    public async Task<ActionResult<SirenEntity<BreachProperties>>> ChooseDatapad(
        [FromBody] DatapadOpenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await datapads.ChooseAsync(Breach, request.AccessCode, cancellationToken);
        await AccessCodeGuessing.RecordAsync(HttpContext, Current.Session.CharacterId, Current.Session.CharacterName,
            result.RetryAfter, cancellationToken);
        return result.Value is { } datapad
            ? Ok(Resources.Breach(Current.Session, Current.Network, datapad))
            : Refused(result.Outcome);
    }

    /// <summary><b>Copy to datapad</b>, for whatever is open in the breach.</summary>
    [HttpPost("copies")]
    public async Task<ActionResult<SirenEntity<BreachCopyProperties>>> Copy(
        [FromBody] BreachCopyCreateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await copies.CopyAsync(Breach,
            new BreachCopyRequest(request.RequestId, request.Source, request.SourceId, request.AttachmentId),
            cancellationToken);
        return result.Value is { } datapad ? Ok(Resources.Copy(datapad)) : Refused(result.Outcome);
    }

    /// <summary>
    /// Serves a picture or video that something open in the breach places, with range requests. Nothing may keep it, since
    /// it closes with the breach.
    /// </summary>
    [HttpGet("media/{mediaId:guid}/content")]
    public async Task<IActionResult> GetMedia(Guid mediaId, CancellationToken cancellationToken)
    {
        if (await media.OpenAsync(Breach, mediaId, cancellationToken) is not { } stored)
        {
            return DeviceErrorResults.Create(HttpContext, MediaErrors.ToApiException(MediaOutcome.NotFound));
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(stored.Content, stored.MediaType, enableRangeProcessing: true);
    }

    private ObjectResult Refused(DatapadReaderOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, DatapadReaderErrors.ToApiException(outcome));
}
