using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Api.Storages;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <summary>
/// The datapads the signed-in character reads (WEBFORM-17, WEBFORM-18). Opening one answers with an opening, and every later request
/// names it; the character, the session and the network come from the character session only.
/// </summary>
[ApiController]
[Route("api/v1/device/datapads")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class DatapadReaderController(IDatapadReaderService datapads, IApplicationText text) : ControllerBase
{
    private DatapadReaderResources Resources => new(text, Request.PathBase);

    private DatapadReader Reader
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new DatapadReader(current.Session.SessionId, current.Session.CharacterId, current.Network.NetworkId);
        }
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<SirenEntity<DatapadReaderProperties>> GetReader() => Ok(Resources.Reader());

    [HttpPost("openings")]
    public async Task<ActionResult<SirenEntity<OpenedDatapadProperties>>> Open(
        [FromBody] DatapadOpenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await datapads.OpenAsync(Reader, request.AccessCode, cancellationToken);
        if (result.RetryAfter is { } retryAfter)
        {
            await RecordGuessingAsync(retryAfter, cancellationToken);
        }

        return result.Value is { } opened
            ? Created(Resources.OpeningPath(opened.OpeningId), Resources.Opened(opened))
            : Refused(result.Outcome);
    }

    [HttpGet("openings/{openingId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<OpenedDatapadProperties>>> GetOpened(
        Guid openingId,
        CancellationToken cancellationToken)
    {
        var result = await datapads.GetOpenedAsync(Reader, openingId, cancellationToken);
        return result.Value is { } opened ? Ok(Resources.Opened(opened)) : Refused(result.Outcome);
    }

    [HttpGet("openings/{openingId:guid}/files/{fileId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<OpenedDatapadFileProperties>>> GetFile(
        Guid openingId,
        Guid fileId,
        CancellationToken cancellationToken)
    {
        var result = await datapads.GetFileAsync(Reader, openingId, fileId, cancellationToken);
        return result.Value is { } file ? Ok(Resources.File(file)) : Refused(result.Outcome);
    }

    /// <summary><b>Save to Storage</b>: copies the file to the top folder of the character's Storage.</summary>
    [HttpPost("openings/{openingId:guid}/files/{fileId:guid}/saved-copies")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> SaveFile(
        Guid openingId,
        Guid fileId,
        [FromBody] DatapadFileSaveRequest request,
        CancellationToken cancellationToken)
    {
        var result = await datapads.SaveToStorageAsync(Reader, openingId, fileId, request.RequestId, cancellationToken);
        var storage = new StorageResources(text, Request.PathBase);
        return result.Value is { } saved
            ? Created(storage.FilePath(saved.ItemId), storage.Saved(saved, isFolder: false))
            : DeviceErrorResults.Create(HttpContext, StorageErrors.ToApiException(result.Outcome));
    }

    /// <summary>Names the character in the warning, so game masters can tell who is guessing codes.</summary>
    private ValueTask RecordGuessingAsync(TimeSpan retryAfter, CancellationToken cancellationToken)
    {
        var character = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session;
        var source =
            $"character \"{character.Name}\" ({character.CharacterId}) at {RateLimitRejections.ClientAddress(HttpContext)}";
        return RateLimitRejections.RecordAsync(HttpContext, DatapadAccessCodes.WrongCodeWindow, retryAfter,
            "datapad access code", character.CharacterId.ToString("D"), _ => Task.FromResult(source), cancellationToken);
    }

    private ObjectResult Refused(DatapadReaderOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, DatapadReaderErrors.ToApiException(outcome));
}
