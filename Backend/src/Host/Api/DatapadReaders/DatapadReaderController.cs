using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Api.Storages;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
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
public sealed class DatapadReaderController(
    IDatapadReaderService datapads,
    IDatapadDeletionService deletions,
    IApplicationText text) : ControllerBase
{
    private DatapadReaderResources Resources => new(text, Request.PathBase);

    private DatapadReader Reader
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new DatapadReader(current.Session.SessionId, current.Session.CharacterId, current.Network.NetworkId,
                current.Device.DeviceId);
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
        await AccessCodeGuessing.RecordAsync(HttpContext, result.RetryAfter, cancellationToken);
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
        var result = await datapads.SaveToStorageAsync(Reader, openingId, fileId, request.RequestId,
            request.AcceptsLessProtectedCopy, cancellationToken);
        var storage = new StorageResources(text, Request.PathBase);
        return result.Value is { } saved
            ? Created(storage.FilePath(saved.ItemId), storage.Saved(saved, isFolder: false))
            : DeviceErrorResults.Create(HttpContext, StorageErrors.ToApiException(result.Outcome));
    }

    /// <summary>The player saw the text of a hacked file decode, so the file never shows that again (SPEC-37).</summary>
    [HttpPost("openings/{openingId:guid}/files/{fileId:guid}/decoding")]
    public async Task<ActionResult> MarkDecoded(Guid openingId, Guid fileId, CancellationToken cancellationToken)
    {
        var outcome = await datapads.MarkDecodedAsync(Reader, openingId, fileId, cancellationToken);
        return outcome == DatapadReaderOutcome.Succeeded ? NoContent() : Refused(outcome);
    }

    /// <summary>Deletes an empty folder from a read-write datapad (SPEC-66).</summary>
    [HttpDelete("openings/{openingId:guid}/folders/{folderId:guid}")]
    public Task<ActionResult<SirenEntity<DeletedDatapadItemProperties>>> DeleteFolder(
        Guid openingId,
        Guid folderId,
        [FromBody] DatapadItemDeleteRequest request,
        CancellationToken cancellationToken) =>
        DeleteAsync(new DatapadDeletion(request.RequestId, openingId, IsFolder: true, folderId, request.Version), cancellationToken);

    [HttpDelete("openings/{openingId:guid}/files/{fileId:guid}")]
    public Task<ActionResult<SirenEntity<DeletedDatapadItemProperties>>> DeleteFile(
        Guid openingId,
        Guid fileId,
        [FromBody] DatapadItemDeleteRequest request,
        CancellationToken cancellationToken) =>
        DeleteAsync(new DatapadDeletion(request.RequestId, openingId, IsFolder: false, fileId, request.Version), cancellationToken);

    /// <summary>Settles a delete whose answer never arrived, so the client can safely go on with a new one.</summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedDatapadRequestProperties>>> CloseRequest(
        [FromBody] DatapadRequestCloseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await deletions.CloseRequestAsync(Reader, request.RequestId, cancellationToken);
        return result.Value is { } closed ? Ok(Resources.Closed(closed)) : Refused(result.Outcome);
    }

    private async Task<ActionResult<SirenEntity<DeletedDatapadItemProperties>>> DeleteAsync(DatapadDeletion deletion, CancellationToken cancellationToken)
    {
        var outcome = await deletions.DeleteAsync(Reader, deletion, cancellationToken);
        return outcome == DatapadReaderOutcome.Succeeded
            ? Ok(Resources.Deleted(deletion.OpeningId, deletion.ItemId))
            : Refused(outcome);
    }

    private ObjectResult Refused(DatapadReaderOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, DatapadReaderErrors.ToApiException(outcome));
}
