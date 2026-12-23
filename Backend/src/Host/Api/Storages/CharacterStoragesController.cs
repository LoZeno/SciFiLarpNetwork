using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Players;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <summary>
/// A character's Storages and personal files, read-only, for readers and administrators (SPEC-39). Every request is
/// authorized on its own; nothing here writes, so looking at a Storage nobody has used gives it no identifier.
/// </summary>
[ApiController]
[Route("api/v1/characters/{characterId:guid}/storages")]
[Produces(SirenMediaTypes.Json)]
[Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CharacterStoragesController(ICharacterStorageService storages, IApplicationText text)
    : ControllerBase
{
    private CharacterStorageResources Resources => new(text, Request.PathBase);

    [HttpGet]
    public async Task<ActionResult<SirenEntity<CharacterStorageCollectionProperties>>> GetStorages(Guid characterId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Collection(characterId,
            await storages.GetStoragesAsync(characterId, cancellationToken) ?? throw Missing()));

    [HttpGet("{networkId:guid}")]
    public async Task<ActionResult<SirenEntity<CharacterStorageDetails>>> GetStorage(Guid characterId, Guid networkId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Storage(await storages.GetStorageAsync(characterId, networkId, cancellationToken) ?? throw Missing()));

    [HttpGet("{networkId:guid}/files/{fileId:guid}")]
    public async Task<ActionResult<SirenEntity<CharacterStorageFileDetails>>> GetFile(Guid characterId, Guid networkId,
        Guid fileId, CancellationToken cancellationToken) =>
        Ok(Resources.File(await storages.GetFileAsync(characterId, networkId, fileId, cancellationToken)
                          ?? throw Missing()));

    private static ApiException Missing() => RosterErrors.ToApiException(RosterOutcome.NotFound);
}
