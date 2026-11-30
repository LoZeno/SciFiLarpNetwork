using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Substances;

[ApiController]
[Route("api/v1/substance-copies")]
[Produces(SirenMediaTypes.Json)]
public sealed class SubstanceCopiesController(ISubstanceCopyService copyService, IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{copyId:guid}")]
    public async Task<ActionResult<SirenEntity<SubstanceCopySummary>>> GetCopy(Guid copyId, CancellationToken cancellationToken) =>
        Ok(Resources.Copy(await copyService.GetCopyAsync(copyId, cancellationToken)
                          ?? throw SubstanceErrors.ToApiException(SubstanceOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{copyId:guid}/deactivate")]
    public async Task<ActionResult<SirenEntity<SubstanceCopySummary>>> DeactivateCopy(Guid copyId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Copy(SubstanceErrors.Unwrap(await copyService.DeactivateCopyAsync(copyId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{copyId:guid}/reactivate")]
    public async Task<ActionResult<SirenEntity<SubstanceCopySummary>>> ReactivateCopy(Guid copyId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Copy(SubstanceErrors.Unwrap(await copyService.ReactivateCopyAsync(copyId, cancellationToken))));

    private SubstanceResources Resources => new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
