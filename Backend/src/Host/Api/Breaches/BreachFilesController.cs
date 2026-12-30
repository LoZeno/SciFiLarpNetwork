using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The folders and files of an open Storage of the breached network (WEBFORM-11). A locked one opens by a hacking challenge
/// on the target <c>personalFolder</c> or <c>personalFile</c>.
/// </summary>
[ApiController]
[Route("api/v1/device/breach/nodes/{nodeId:guid}/files")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireBreach]
public sealed class BreachFilesController(
    IBreachStorageService storages,
    IGameSettingsService<HackingSettings> hackingSettings,
    IApplicationText text) : ControllerBase
{
    private OpenBreach Breach => HttpContext.Features.GetRequiredFeature<OpenBreach>();

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<BreachFilesProperties>>> GetFiles(Guid nodeId,
        CancellationToken cancellationToken)
    {
        var result = await storages.GetAsync(Breach, nodeId, cancellationToken);
        return result.Value is { } storage
            ? Ok((await ResourcesAsync(cancellationToken)).Files(storage))
            : Refused(result.Refusal!.Value);
    }

    /// <summary>Reads an open file. It is a command because the first reading goes to the hacking log.</summary>
    [HttpPost("{fileId:guid}/open")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<OpenBreachFileProperties>>> OpenFile(Guid nodeId, Guid fileId,
        CancellationToken cancellationToken)
    {
        var result = await storages.OpenFileAsync(Breach, nodeId, fileId, cancellationToken);
        return result.Value is { } file
            ? Ok((await ResourcesAsync(cancellationToken)).OpenFile(file))
            : Refused(result.Refusal!.Value);
    }

    /// <summary>Records that the text of a hacked file was shown decoding.</summary>
    [HttpPost("{fileId:guid}/decoding")]
    public async Task<IActionResult> MarkDecoded(Guid nodeId, Guid fileId, CancellationToken cancellationToken) =>
        await storages.MarkDecodedAsync(Breach, nodeId, fileId, cancellationToken) is { } refusal
            ? Refused(refusal)
            : NoContent();

    private ObjectResult Refused(BreachNodeRefusal refusal) =>
        DeviceErrorResults.Create(HttpContext, BreachErrors.ToApiException(refusal));

    private async Task<BreachFileResources> ResourcesAsync(CancellationToken cancellationToken) =>
        new(text, Request.PathBase, (await hackingSettings.GetAsync(cancellationToken)).Values.ShowLevelsToHackers);
}
