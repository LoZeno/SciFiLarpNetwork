using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.DatapadReaders;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>
/// <b>Hack a datapad</b> on the Computer screen (SPEC-37), for characters with Access Hacking. It shows what is locked; the
/// challenges themselves are started and played like every other one.
/// </summary>
[ApiController]
[Route("api/v1/device/computer/datapad-openings")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[RequireGameFlag(GameFlag.AccessHacking)]
public sealed class ComputerDatapadsController(IDatapadHackingService datapads, IApplicationText text) : ControllerBase
{
    private ComputerResources Resources => new(text, Request.PathBase);

    private DatapadReader Reader
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new DatapadReader(current.Session.SessionId, current.Session.CharacterId, current.Network.NetworkId,
                current.Device.DeviceId);
        }
    }

    [HttpPost]
    public async Task<ActionResult<SirenEntity<HackedDatapadProperties>>> Open(
        [FromBody] DatapadOpenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await datapads.OpenAsync(Reader, request.AccessCode, cancellationToken);
        await AccessCodeGuessing.RecordAsync(HttpContext, result.RetryAfter, cancellationToken);
        return result.Value is { } opened
            ? Created(Resources.DatapadPath(opened.OpeningId), Resources.Datapad(opened))
            : Refused(result.Outcome);
    }

    [HttpGet("{openingId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<HackedDatapadProperties>>> GetOpened(
        Guid openingId,
        CancellationToken cancellationToken)
    {
        var result = await datapads.GetOpenedAsync(Reader, openingId, cancellationToken);
        return result.Value is { } opened ? Ok(Resources.Datapad(opened)) : Refused(result.Outcome);
    }

    private ObjectResult Refused(DatapadReaderOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, DatapadReaderErrors.ToApiException(outcome));
}
