using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

[ApiController]
[Route("api/v1/datapad-copies")]
[Produces(SirenMediaTypes.Json)]
public sealed class DatapadCopiesController(IDatapadCopyService copyService, IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{copyId:guid}")]
    public async Task<ActionResult<SirenEntity<DatapadCopySummary>>> GetCopy(Guid copyId, CancellationToken cancellationToken) =>
        Ok(Resources.Copy(await copyService.GetCopyAsync(copyId, cancellationToken)
                          ?? throw DatapadErrors.ToApiException(DatapadOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{copyId:guid}/deactivate")]
    public async Task<ActionResult<SirenEntity<DatapadCopySummary>>> DeactivateCopy(Guid copyId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Copy(DatapadErrors.Unwrap(await copyService.DeactivateCopyAsync(copyId, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{copyId:guid}/reactivate")]
    public async Task<ActionResult<SirenEntity<DatapadCopySummary>>> ReactivateCopy(Guid copyId,
        CancellationToken cancellationToken) =>
        Ok(Resources.Copy(DatapadErrors.Unwrap(await copyService.ReactivateCopyAsync(copyId, cancellationToken))));

    private DatapadResources Resources => new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
