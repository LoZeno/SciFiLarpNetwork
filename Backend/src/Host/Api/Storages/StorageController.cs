using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.Encryption;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <summary>
/// The signed-in character's Storage on the signed-in network (WEBFORM-08). The character and the network come from
/// the character session only, so a player only ever reaches their own Storage.
/// </summary>
[ApiController]
[Route("api/v1/device/storage")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class StorageController(
    IStorageService storages,
    IStorageCommandService commands,
    IEncryptionRequestService encryptionRequests,
    IApplicationText text) : ControllerBase
{
    private StorageResources Resources => new(text, Request.PathBase);

    private StorageOwner Owner
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new StorageOwner(current.Session.CharacterId, current.Network.NetworkId);
        }
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<StorageProperties>>> GetStorage(CancellationToken cancellationToken)
    {
        var result = await storages.GetStorageAsync(Owner, cancellationToken);
        return result.Value is { } storage ? Ok(Resources.Storage(storage)) : Refused(result.Outcome);
    }

    [HttpGet("files/{fileId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<StorageFileProperties>>> GetFile(Guid fileId,
        CancellationToken cancellationToken)
    {
        var result = await storages.GetFileAsync(Owner, fileId, cancellationToken);
        return result.Value is { } file ? Ok(Resources.File(file)) : Refused(result.Outcome);
    }

    [HttpPost("folders")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> AddFolder(
        [FromBody] StorageFolderAddRequest request,
        CancellationToken cancellationToken) =>
        Added(await commands.AddFolderAsync(Owner, request.RequestId, request.ToFolder(), cancellationToken),
            isFolder: true);

    [HttpPut("folders/{folderId:guid}")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> RenameFolder(
        Guid folderId,
        [FromBody] StorageFolderRenameRequest request,
        CancellationToken cancellationToken) =>
        Changed(await commands.RenameFolderAsync(Owner, request.RequestId, folderId, request.ToEdit(), cancellationToken),
            isFolder: true);

    [HttpPost("folders/{folderId:guid}/move")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> MoveFolder(
        Guid folderId,
        [FromBody] StorageMoveRequest request,
        CancellationToken cancellationToken) =>
        Changed(await commands.MoveAsync(Owner, StorageAction.MoveFolder, request.RequestId, folderId,
            request.ToMove(HttpContext.EncryptionOwner.SessionId), cancellationToken), isFolder: true);

    [HttpDelete("folders/{folderId:guid}")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> RemoveFolder(
        Guid folderId,
        [FromBody] StorageRemoveRequest request,
        CancellationToken cancellationToken) =>
        Removed(await commands.RemoveAsync(Owner, StorageAction.RemoveFolder, request.RequestId, folderId,
            request.Version, cancellationToken));

    [HttpPost("files")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> AddFile(
        [FromBody] StorageFileAddRequest request,
        CancellationToken cancellationToken) =>
        Added(await commands.AddFileAsync(Owner, request.RequestId, request.ToFile(), cancellationToken),
            isFolder: false);

    [HttpPut("files/{fileId:guid}")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> EditFile(
        Guid fileId,
        [FromBody] StorageFileEditRequest request,
        CancellationToken cancellationToken) =>
        Changed(await commands.EditFileAsync(Owner, request.RequestId, fileId, request.ToEdit(), cancellationToken),
            isFolder: false);

    [HttpPost("files/{fileId:guid}/move")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> MoveFile(
        Guid fileId,
        [FromBody] StorageMoveRequest request,
        CancellationToken cancellationToken) =>
        Changed(await commands.MoveAsync(Owner, StorageAction.MoveFile, request.RequestId, fileId,
            request.ToMove(HttpContext.EncryptionOwner.SessionId), cancellationToken), isFolder: false);

    [HttpDelete("files/{fileId:guid}")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> RemoveFile(
        Guid fileId,
        [FromBody] StorageRemoveRequest request,
        CancellationToken cancellationToken) =>
        Removed(await commands.RemoveAsync(Owner, StorageAction.RemoveFile, request.RequestId, fileId,
            request.Version, cancellationToken));

    /// <summary><b>Encrypt</b>: asks for a helper, and gives the code they open the request with.</summary>
    [HttpPost("folders/{folderId:guid}/encryption-requests")]
    public Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> RequestFolderEncryption(Guid folderId,
        CancellationToken cancellationToken) =>
        RequestEncryptionAsync(EncryptedItemKind.Folder, folderId, cancellationToken);

    /// <inheritdoc cref="RequestFolderEncryption"/>
    [HttpPost("files/{fileId:guid}/encryption-requests")]
    public Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> RequestFileEncryption(Guid fileId,
        CancellationToken cancellationToken) =>
        RequestEncryptionAsync(EncryptedItemKind.File, fileId, cancellationToken);

    /// <summary>Asks for a helper to move the folder into an encrypted one, at that folder's level (SPEC-73).</summary>
    [HttpPost("folders/{folderId:guid}/move/encryption-requests")]
    public async Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> RequestFolderMove(
        Guid folderId,
        [FromBody] StorageMoveEncryptionRequest request,
        CancellationToken cancellationToken) =>
        Requested(await encryptionRequests.RequestForMoveAsync(HttpContext.EncryptionOwner, EncryptedItemKind.Folder, folderId,
            request.ParentFolderId, cancellationToken));

    /// <inheritdoc cref="RequestFolderMove"/>
    [HttpPost("files/{fileId:guid}/move/encryption-requests")]
    public async Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> RequestFileMove(
        Guid fileId,
        [FromBody] StorageMoveEncryptionRequest request,
        CancellationToken cancellationToken) =>
        Requested(await encryptionRequests.RequestForMoveAsync(HttpContext.EncryptionOwner, EncryptedItemKind.File, fileId,
            request.ParentFolderId, cancellationToken));

    /// <summary><b>Encrypt</b> beside the page's title: the same for the Storage itself.</summary>
    [HttpPost("encryption-requests")]
    public async Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> RequestStorageEncryption(
        CancellationToken cancellationToken)
    {
        var storage = await storages.GetStorageAsync(Owner, cancellationToken);
        return storage.Value is { } own
            ? await RequestEncryptionAsync(EncryptedItemKind.Storage, own.StorageId, cancellationToken)
            : Refused(storage.Outcome);
    }

    /// <summary>The owner confirms an approved encryption request, which saves the helper's level.</summary>
    [HttpPost("folders/{folderId:guid}/encryption")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> EncryptFolder(
        Guid folderId,
        [FromBody] StorageEncryptionConfirmRequest request,
        CancellationToken cancellationToken) =>
        Changed(await commands.EncryptAsync(Owner, StorageAction.EncryptFolder, request.RequestId, folderId,
            request.ToEncryption(HttpContext.EncryptionOwner.SessionId), cancellationToken), isFolder: true);

    /// <inheritdoc cref="EncryptFolder"/>
    [HttpPost("files/{fileId:guid}/encryption")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> EncryptFile(
        Guid fileId,
        [FromBody] StorageEncryptionConfirmRequest request,
        CancellationToken cancellationToken) =>
        Changed(await commands.EncryptAsync(Owner, StorageAction.EncryptFile, request.RequestId, fileId,
            request.ToEncryption(HttpContext.EncryptionOwner.SessionId), cancellationToken), isFolder: false);

    /// <inheritdoc cref="EncryptFolder"/>
    [HttpPost("encryption")]
    public async Task<ActionResult<SirenEntity<SavedStorageItemProperties>>> EncryptStorage(
        [FromBody] StorageEncryptionConfirmRequest request,
        CancellationToken cancellationToken)
    {
        var storage = await storages.GetStorageAsync(Owner, cancellationToken);
        if (storage.Value is not { } own)
        {
            return Refused(storage.Outcome);
        }

        var result = await commands.EncryptAsync(Owner, StorageAction.EncryptStorage, request.RequestId, own.StorageId,
            request.ToEncryption(HttpContext.EncryptionOwner.SessionId), cancellationToken);
        return result.Value is { } saved ? Ok(Resources.Encrypted(saved)) : Refused(result.Outcome);
    }

    /// <summary>Settles a request whose answer never arrived, so the client can safely go on with a new one.</summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedStorageRequestProperties>>> CloseRequest(
        [FromBody] StorageRequestCloseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.CloseRequestAsync(Owner, request.Action, request.RequestId, cancellationToken);
        return result.Value is { } closed ? Ok(Resources.Closed(request.Action, closed)) : Refused(result.Outcome);
    }

    /// <summary>Shows the body being written. Saves nothing.</summary>
    [HttpPost("body-preview")]
    public async Task<ActionResult<SirenEntity<ContentPreviewProperties>>> PreviewBody(
        [FromBody] StorageBodyPreviewRequest request,
        CancellationToken cancellationToken)
    {
        var result = await storages.PreviewBodyAsync(Owner, request.FileId, request.Body, cancellationToken);
        return result.Value is { } blocks ? Ok(Resources.Preview(blocks)) : Refused(result.Outcome);
    }

    private async Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> RequestEncryptionAsync(
        EncryptedItemKind itemKind, Guid itemId, CancellationToken cancellationToken) =>
        Requested(await encryptionRequests.RequestForItemAsync(HttpContext.EncryptionOwner, itemKind, itemId,
            cancellationToken));

    private ActionResult<SirenEntity<EncryptionRequestProperties>> Requested(EncryptionResult<EncryptionRequest> result)
    {
        var resources = new EncryptionRequestResources(text, Request.PathBase);
        return result.Value is { } created
            ? Created(resources.RequestPath(created.EncryptionRequestId), resources.Request(created))
            : DeviceErrorResults.Create(HttpContext, EncryptionErrors.ToApiException(result));
    }

    private ActionResult<SirenEntity<SavedStorageItemProperties>> Added(StorageResult<SavedStorageItem> result,
        bool isFolder) =>
        result.Value is { } saved
            ? Created(isFolder ? Resources.FolderPath(saved.ItemId) : Resources.FilePath(saved.ItemId),
                Resources.Saved(saved, isFolder))
            : Refused(result.Outcome);

    private ActionResult<SirenEntity<SavedStorageItemProperties>> Changed(StorageResult<SavedStorageItem> result,
        bool isFolder) =>
        result.Value is { } saved ? Ok(Resources.Saved(saved, isFolder)) : Refused(result.Outcome);

    private ActionResult<SirenEntity<SavedStorageItemProperties>> Removed(StorageResult<SavedStorageItem> result) =>
        result.Value is { } removed ? Ok(Resources.Removed(removed)) : Refused(result.Outcome);

    private ObjectResult Refused(StorageOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, StorageErrors.ToApiException(outcome));
}
