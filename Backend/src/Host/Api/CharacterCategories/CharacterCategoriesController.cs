using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CharacterCategories;

/// <summary>The species list (<c>/species</c>) and the character-type list (<c>/character-types</c>), which share every rule.</summary>
[ApiController]
[Route("api/v1/{list:regex(^(species|character-types)$)}")]
[Produces(SirenMediaTypes.Json)]
public sealed class CharacterCategoriesController(ICharacterCategoryService categoryService, IApplicationText text)
    : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<CharacterCategoryCollectionProperties>>> GetEntries(
        string list,
        [FromQuery] bool includeArchived,
        CancellationToken cancellationToken)
    {
        var categoryList = ListOf(list);
        return Ok(Resources.Collection(categoryList,
            await categoryService.GetEntriesAsync(categoryList, includeArchived, cancellationToken), includeArchived));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{entryId:guid}")]
    public async Task<ActionResult<SirenEntity<CharacterCategorySummary>>> GetEntry(
        string list,
        Guid entryId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Entry(await categoryService.GetEntryAsync(ListOf(list), entryId, cancellationToken)
                           ?? throw CatalogErrors.ToApiException(CatalogOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<CharacterCategorySummary>>> CreateEntry(
        string list,
        [FromBody] CharacterCategoryCreateRequest request,
        CancellationToken cancellationToken)
    {
        var entry = CatalogErrors.Unwrap(
            await categoryService.CreateEntryAsync(ListOf(list), request.ToDefinition(), cancellationToken));
        return StatusCode(StatusCodes.Status201Created, Resources.Entry(entry));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{entryId:guid}")]
    public async Task<ActionResult<SirenEntity<CharacterCategorySummary>>> UpdateEntry(
        string list,
        Guid entryId,
        [FromBody] CharacterCategoryUpdateRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Entry(CatalogErrors.Unwrap(await categoryService.UpdateEntryAsync(
            ListOf(list),
            entryId,
            request.Version,
            request.ToDefinition(),
            cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{entryId:guid}/archive")]
    public async Task<ActionResult<SirenEntity<CharacterCategorySummary>>> ArchiveEntry(
        string list,
        Guid entryId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Entry(CatalogErrors.Unwrap(
            await categoryService.ArchiveEntryAsync(ListOf(list), entryId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{entryId:guid}/unarchive")]
    public async Task<ActionResult<SirenEntity<CharacterCategorySummary>>> UnarchiveEntry(
        string list,
        Guid entryId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Entry(CatalogErrors.Unwrap(
            await categoryService.UnarchiveEntryAsync(ListOf(list), entryId, cancellationToken))));

    private CharacterCategoryResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));

    /// <summary>The route constraint admits only the two list segments.</summary>
    private static CharacterCategoryList ListOf(string segment) =>
        CharacterCategoryResources.ListOf(segment) ?? throw CatalogErrors.ToApiException(CatalogOutcome.NotFound);
}
