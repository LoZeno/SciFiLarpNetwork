using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Substances;

[ApiController]
[Route("api/v1/substance-types")]
[Produces(SirenMediaTypes.Json)]
public sealed class SubstanceTypesController(ISubstanceTypeService substanceTypeService, IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<SubstanceTypeCollectionProperties>>> GetSubstanceTypes(
        [FromQuery] bool includeArchived,
        CancellationToken cancellationToken) =>
        Ok(Resources.SubstanceTypeCollection(
            await substanceTypeService.GetSubstanceTypesAsync(includeArchived, cancellationToken), includeArchived));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{substanceTypeId:guid}")]
    public async Task<ActionResult<SirenEntity<SubstanceTypeSummary>>> GetSubstanceType(Guid substanceTypeId,
        CancellationToken cancellationToken) =>
        Ok(Resources.SubstanceType(await substanceTypeService.GetSubstanceTypeAsync(substanceTypeId, cancellationToken)
                                   ?? throw SubstanceErrors.ToApiException(SubstanceOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<SubstanceTypeSummary>>> CreateSubstanceType(
        [FromBody] SubstanceTypeCreateRequest request,
        CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, Resources.SubstanceType(SubstanceErrors.Unwrap(
            await substanceTypeService.CreateSubstanceTypeAsync(request.Name, request.Role, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{substanceTypeId:guid}")]
    public async Task<ActionResult<SirenEntity<SubstanceTypeSummary>>> RenameSubstanceType(
        Guid substanceTypeId,
        [FromBody] SubstanceTypeRenameRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.SubstanceType(SubstanceErrors.Unwrap(await substanceTypeService.RenameSubstanceTypeAsync(
            substanceTypeId, request.Version, request.Name, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{substanceTypeId:guid}/archive")]
    public async Task<ActionResult<SirenEntity<SubstanceTypeSummary>>> ArchiveSubstanceType(Guid substanceTypeId,
        CancellationToken cancellationToken) =>
        Ok(Resources.SubstanceType(SubstanceErrors.Unwrap(
            await substanceTypeService.ArchiveSubstanceTypeAsync(substanceTypeId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{substanceTypeId:guid}/unarchive")]
    public async Task<ActionResult<SirenEntity<SubstanceTypeSummary>>> UnarchiveSubstanceType(Guid substanceTypeId,
        CancellationToken cancellationToken) =>
        Ok(Resources.SubstanceType(SubstanceErrors.Unwrap(
            await substanceTypeService.UnarchiveSubstanceTypeAsync(substanceTypeId, cancellationToken))));

    private SubstanceResources Resources => new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
