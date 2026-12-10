using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>Issues, lists and cancels one-time registration codes in the Management application.</summary>
[ApiController]
[Route("api/v1/devices/registration-codes")]
[Produces(SirenMediaTypes.Json)]
public sealed class RegistrationCodesController(
    IRegistrationCodeService codes,
    INetworkService networkService,
    IApplicationText text) : ControllerBase
{
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<RegistrationCodeCollectionProperties>>> GetCodes(
        CancellationToken cancellationToken)
    {
        var unused = await codes.GetUnusedCodesAsync(cancellationToken);
        return Ok((await ResourcesAsync(cancellationToken)).CodeCollection(unused));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<IssuedRegistrationCodeProperties>>> IssueCode(
        [FromBody] RegistrationCodeIssueRequest request,
        CancellationToken cancellationToken)
    {
        var result = await codes.IssueAsync(request.NetworkIds, cancellationToken);
        if (result.Value is not { } issue)
        {
            throw DeviceErrors.ToApiException(result.Outcome);
        }

        return StatusCode(StatusCodes.Status201Created, (await ResourcesAsync(cancellationToken)).IssuedCode(issue));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpDelete("{codeId:guid}")]
    public async Task<IActionResult> CancelCode(Guid codeId, CancellationToken cancellationToken)
    {
        var outcome = await codes.CancelAsync(codeId, cancellationToken);
        return outcome == DeviceOutcome.Succeeded ? NoContent() : throw DeviceErrors.ToApiException(outcome);
    }

    private async Task<DeviceAdministrationResources> ResourcesAsync(CancellationToken cancellationToken) =>
        new(
            text,
            Request.PathBase,
            User.IsInRole(AdministratorRoles.Administrator),
            await networkService.GetNetworksAsync(includeDisabled: true, cancellationToken));
}
