using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Networks;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Substances;

[ApiController]
[Route("api/v1/substances")]
[Produces(SirenMediaTypes.Json)]
public sealed class SubstancesController(
    ISubstanceService substanceService,
    ISubstanceImageService imageService,
    ISubstanceCopyService copyService,
    IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<SubstanceCollectionProperties>>> GetSubstances(
        [FromQuery] string? search,
        [FromQuery] Guid? substanceTypeId,
        [FromQuery] bool includeArchived,
        [FromQuery] SubstanceRole? role,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var query = new SubstanceQuery(search, substanceTypeId, includeArchived, page, role);
        return Ok(Resources.SubstanceCollection(await substanceService.GetSubstancesAsync(query, cancellationToken), query));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{substanceId:guid}")]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> GetSubstance(Guid substanceId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(await substanceService.GetSubstanceAsync(substanceId, cancellationToken)
                               ?? throw SubstanceErrors.ToApiException(SubstanceOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{substanceId:guid}/copies")]
    public async Task<ActionResult<SirenEntity<SubstanceCopyCollectionProperties>>> GetCopies(Guid substanceId,
        CancellationToken cancellationToken) =>
        Ok(Resources.CopyCollection(substanceId, await copyService.GetCopiesAsync(substanceId, cancellationToken)
                                                 ?? throw SubstanceErrors.ToApiException(SubstanceOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> CreateSubstance(
        [FromBody] SubstanceCreateRequest request,
        CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, Resources.Substance(SubstanceErrors.Unwrap(
            await substanceService.CreateSubstanceAsync(request.ToCreation(), cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{substanceId:guid}")]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> UpdateSubstance(
        Guid substanceId,
        [FromBody] SubstanceUpdateRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(SubstanceErrors.Unwrap(await substanceService.UpdateSubstanceAsync(
            substanceId, request.Version, request.ToDefinition(), cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{substanceId:guid}/archive")]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> ArchiveSubstance(Guid substanceId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(SubstanceErrors.Unwrap(await substanceService.ArchiveSubstanceAsync(substanceId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{substanceId:guid}/unarchive")]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> UnarchiveSubstance(Guid substanceId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(SubstanceErrors.Unwrap(await substanceService.UnarchiveSubstanceAsync(substanceId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{substanceId:guid}/ingredients")]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> AddIngredient(
        Guid substanceId,
        [FromBody] SubstanceIngredientAddRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(SubstanceErrors.Unwrap(await substanceService.AddIngredientAsync(
            substanceId, request.Version, request.SubstanceId, request.Quantity, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{substanceId:guid}/ingredients/{ingredientId:guid}")]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> ChangeIngredientQuantity(
        Guid substanceId,
        Guid ingredientId,
        [FromBody] SubstanceIngredientQuantityRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(SubstanceErrors.Unwrap(await substanceService.ChangeIngredientQuantityAsync(
            substanceId, request.Version, ingredientId, request.Quantity, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpDelete("{substanceId:guid}/ingredients/{ingredientId:guid}")]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> RemoveIngredient(
        Guid substanceId,
        Guid ingredientId,
        [FromBody] SubstanceVersionRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(SubstanceErrors.Unwrap(
            await substanceService.RemoveIngredientAsync(substanceId, request.Version, ingredientId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{substanceId:guid}/image")]
    [RequestSizeLimit(NetworkLimits.MaximumImageRequestBytes)]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> SetImage(
        Guid substanceId,
        [FromBody] SubstanceImageRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(SubstanceErrors.Unwrap(
            await imageService.SetImageAsync(substanceId, request.Version, request.Content, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpDelete("{substanceId:guid}/image")]
    public async Task<ActionResult<SirenEntity<SubstanceSummary>>> RemoveImage(
        Guid substanceId,
        [FromBody] SubstanceVersionRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Substance(SubstanceErrors.Unwrap(
            await imageService.RemoveImageAsync(substanceId, request.Version, cancellationToken))));

    private SubstanceResources Resources => new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
