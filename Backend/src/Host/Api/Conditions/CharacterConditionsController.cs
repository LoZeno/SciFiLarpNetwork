using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Conditions;

[ApiController]
[Route("api/v1/characters/{characterId:guid}/conditions")]
[Produces(SirenMediaTypes.Json)]
public sealed class CharacterConditionsController(ICharacterConditionService conditionService, IApplicationText text)
    : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<CharacterConditionsSummary>>> GetCharacterConditions(Guid characterId,
        CancellationToken cancellationToken) =>
        Ok(Resources.CharacterConditions(await conditionService.GetCharacterConditionsAsync(characterId, cancellationToken)
                                         ?? throw ConditionErrors.ToApiException(ConditionOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<CharacterConditionsSummary>>> AssignCondition(
        Guid characterId,
        [FromBody] CharacterConditionRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.CharacterConditions(ConditionErrors.Unwrap(await conditionService.AssignConditionAsync(
            characterId, request.Version, request.ConditionId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("remove")]
    public async Task<ActionResult<SirenEntity<CharacterConditionsSummary>>> RemoveCondition(
        Guid characterId,
        [FromBody] CharacterConditionRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.CharacterConditions(ConditionErrors.Unwrap(await conditionService.RemoveConditionAsync(
            characterId, request.Version, request.ConditionId, cancellationToken))));

    private ConditionResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
