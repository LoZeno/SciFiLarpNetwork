using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Players;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <summary>
/// A character's Storages and personal files for readers and administrators (SPEC-39). Every request is authorized on its
/// own. Looking at a Storage nobody has used gives it no identifier; an administrator who sets its level does (SPEC-69).
/// </summary>
[ApiController]
[Route("api/v1/characters/{characterId:guid}/storages")]
[Produces(SirenMediaTypes.Json)]
[Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CharacterStoragesController(
    ICharacterStorageService storages,
    ICharacterStorageLevelService levels,
    IApplicationText text) : ControllerBase
{
    private CharacterStorageResources Resources => new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));

    [HttpGet]
    public async Task<ActionResult<SirenEntity<CharacterStorageCollectionProperties>>> GetStorages(Guid characterId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Collection(characterId,
            await storages.GetStoragesAsync(characterId, cancellationToken) ?? throw Missing()));

    [HttpGet("{networkId:guid}")]
    public async Task<ActionResult<SirenEntity<CharacterStorageDetails>>> GetStorage(Guid characterId, Guid networkId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Storage(await storages.GetStorageAsync(characterId, networkId, cancellationToken) ?? throw Missing()));

    [HttpPut("{networkId:guid}/level")]
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    public async Task<ActionResult<SirenEntity<CharacterStorageDetails>>> SetLevel(
        Guid characterId,
        Guid networkId,
        [FromBody] CharacterStorageLevelRequest request,
        CancellationToken cancellationToken)
    {
        var result = await levels.SetLevelAsync(characterId, networkId, request.ToChange(), cancellationToken);
        return result.Value is { } storage
            ? Ok(Resources.Storage(storage))
            : throw RosterErrors.ToApiException(result.Outcome);
    }

    [HttpGet("{networkId:guid}/files/{fileId:guid}")]
    public async Task<ActionResult<SirenEntity<CharacterStorageFileDetails>>> GetFile(Guid characterId, Guid networkId,
        Guid fileId, CancellationToken cancellationToken) =>
        Ok(Resources.File(await storages.GetFileAsync(characterId, networkId, fileId, cancellationToken)
                          ?? throw Missing()));

    private static ApiException Missing() => RosterErrors.ToApiException(RosterOutcome.NotFound);
}
