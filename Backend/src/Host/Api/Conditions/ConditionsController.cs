using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Conditions;

[ApiController]
[Route("api/v1/conditions")]
[Produces(SirenMediaTypes.Json)]
public sealed class ConditionsController(IConditionService conditionService, IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<ConditionCollectionProperties>>> GetConditions(
        [FromQuery] bool includeArchived,
        CancellationToken cancellationToken) =>
        Ok(Resources.ConditionCollection(await conditionService.GetConditionsAsync(includeArchived, cancellationToken),
            includeArchived));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{conditionId:guid}")]
    public async Task<ActionResult<SirenEntity<ConditionSummary>>> GetCondition(Guid conditionId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Condition(await conditionService.GetConditionAsync(conditionId, cancellationToken)
                               ?? throw ConditionErrors.ToApiException(ConditionOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<ConditionSummary>>> CreateCondition(
        [FromBody] ConditionCreateRequest request,
        CancellationToken cancellationToken)
    {
        var condition = ConditionErrors.Unwrap(await conditionService.CreateConditionAsync(
            new ConditionDefinition(request.Name, request.Description) { SampleCodes = request.SampleCodes }, cancellationToken));
        return StatusCode(StatusCodes.Status201Created, Resources.Condition(condition));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut("{conditionId:guid}")]
    public async Task<ActionResult<SirenEntity<ConditionSummary>>> UpdateCondition(
        Guid conditionId,
        [FromBody] ConditionUpdateRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Condition(ConditionErrors.Unwrap(await conditionService.UpdateConditionAsync(
            conditionId,
            request.Version,
            new ConditionDefinition(request.Name, request.Description) { SampleCodes = request.SampleCodes },
            cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{conditionId:guid}/archive")]
    public async Task<ActionResult<SirenEntity<ConditionSummary>>> ArchiveCondition(Guid conditionId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Condition(ConditionErrors.Unwrap(await conditionService.ArchiveConditionAsync(conditionId,
            cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{conditionId:guid}/unarchive")]
    public async Task<ActionResult<SirenEntity<ConditionSummary>>> UnarchiveCondition(Guid conditionId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Condition(ConditionErrors.Unwrap(await conditionService.UnarchiveConditionAsync(conditionId,
            cancellationToken))));

    private ConditionResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
