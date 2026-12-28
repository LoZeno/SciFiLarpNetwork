using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

[ApiController]
[Route("api/v1/datapads")]
[Produces(SirenMediaTypes.Json)]
public sealed class DatapadsController(
    IDatapadService datapadService,
    IDatapadTreeService treeService,
    IDatapadRestoreService restoreService,
    IDatapadCopyService copyService,
    IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<DatapadCollectionProperties>>> GetDatapads(
        [FromQuery] string? search,
        [FromQuery] bool includeArchived,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var query = new DatapadQuery(search, includeArchived, page);
        return Ok(Resources.DatapadCollection(await datapadService.GetDatapadsAsync(query, cancellationToken), query));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{datapadId:guid}")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> GetDatapad(Guid datapadId, CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(await datapadService.GetDatapadAsync(datapadId, cancellationToken)
                             ?? throw DatapadErrors.ToApiException(DatapadOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{datapadId:guid}/copies")]
    public async Task<ActionResult<SirenEntity<DatapadCopyCollectionProperties>>> GetCopies(Guid datapadId,
        CancellationToken cancellationToken) =>
        Ok(Resources.CopyCollection(datapadId, await copyService.GetCopiesAsync(datapadId, cancellationToken)
                                               ?? throw DatapadErrors.ToApiException(DatapadOutcome.NotFound)));

    /// <summary>Creates a datapad. A repeated request returns the datapad already created.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> CreateDatapad(
        [FromBody] DatapadCreateRequest request,
        CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, Resources.Datapad(DatapadErrors.Unwrap(
            await datapadService.CreateDatapadAsync(request.DatapadId, request.ToDefinition(), cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{datapadId:guid}")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> UpdateDatapad(
        Guid datapadId,
        [FromBody] DatapadUpdateRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(await datapadService.UpdateDatapadAsync(
            datapadId, request.Version, request.ToDefinition(), cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{datapadId:guid}/archive")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> ArchiveDatapad(Guid datapadId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(await datapadService.ArchiveDatapadAsync(datapadId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{datapadId:guid}/unarchive")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> UnarchiveDatapad(Guid datapadId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(await datapadService.UnarchiveDatapadAsync(datapadId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{datapadId:guid}/folders")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> AddFolder(
        Guid datapadId,
        [FromBody] DatapadFolderCreateRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(await treeService.AddFolderAsync(
            datapadId, request.FolderId, request.ToDefinition(), cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{datapadId:guid}/folders/{folderId:guid}")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> EditFolder(
        Guid datapadId,
        Guid folderId,
        [FromBody] DatapadFolderEditRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(await treeService.EditFolderAsync(
            datapadId, folderId, request.Version, request.ToDefinition(), cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpDelete("{datapadId:guid}/folders/{folderId:guid}")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> RemoveFolder(
        Guid datapadId,
        Guid folderId,
        [FromBody] DatapadVersionRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(
            await treeService.RemoveFolderAsync(datapadId, folderId, request.Version, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{datapadId:guid}/files/{fileId:guid}")]
    public async Task<ActionResult<SirenEntity<DatapadFileDetails>>> GetFile(Guid datapadId, Guid fileId,
        CancellationToken cancellationToken) =>
        Ok(Resources.File(await treeService.GetFileAsync(datapadId, fileId, cancellationToken)
                          ?? throw DatapadErrors.ToApiException(DatapadOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{datapadId:guid}/files")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> AddFile(
        Guid datapadId,
        [FromBody] DatapadFileCreateRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(await treeService.AddFileAsync(
            datapadId, request.FileId, request.ToDefinition(), cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{datapadId:guid}/files/{fileId:guid}")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> EditFile(
        Guid datapadId,
        Guid fileId,
        [FromBody] DatapadFileEditRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(await treeService.EditFileAsync(
            datapadId, fileId, request.Version, request.ToDefinition(), cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpDelete("{datapadId:guid}/files/{fileId:guid}")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> RemoveFile(
        Guid datapadId,
        Guid fileId,
        [FromBody] DatapadVersionRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(
            await treeService.RemoveFileAsync(datapadId, fileId, request.Version, cancellationToken))));

    /// <summary>The folders and files that players and game masters deleted.</summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{datapadId:guid}/deleted-items")]
    public async Task<ActionResult<SirenEntity<DeletedDatapadItemsProperties>>> GetDeletedItems(Guid datapadId,
        CancellationToken cancellationToken) =>
        Ok(Resources.DeletedItems(await restoreService.GetDeletedItemsAsync(datapadId, cancellationToken)
                                  ?? throw DatapadErrors.ToApiException(DatapadOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{datapadId:guid}/deleted-items/{itemId:guid}/restore")]
    public async Task<ActionResult<SirenEntity<DatapadDetails>>> RestoreItem(
        Guid datapadId,
        Guid itemId,
        [FromBody] DatapadRestoreRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Datapad(DatapadErrors.Unwrap(await restoreService.RestoreAsync(
            datapadId, itemId, request.Version, request.ConfirmedLevel, cancellationToken))));

    private DatapadResources Resources => new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
