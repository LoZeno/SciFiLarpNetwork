using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.Encryption;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>
/// The Computer screen, where characters with Access Cybersecurity approve encryption requests (WEBFORM-22). The highest
/// level a helper can give comes from their skills. Everything here is fiction: nothing is encrypted, scanned or run.
/// </summary>
[ApiController]
[Route("api/v1/device/computer")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[RequireGameFlag(GameFlag.AccessCybersecurity)]
public sealed class ComputerController(IEncryptionRequestService encryptionRequests, IApplicationText text) : ControllerBase
{
    private ComputerResources Resources => new(text, Request.PathBase);

    private EncryptionHelper Helper
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new EncryptionHelper(current.Session.CharacterId, current.Network.NetworkId);
        }
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<SirenEntity<ComputerScreenProperties>> GetScreen() => Ok(Resources.Screen());

    /// <summary>
    /// Opens a request by its code. Opening it again answers with the helper's current level and the current game settings, and
    /// gives more time only when the helper's game has become longer.
    /// </summary>
    [HttpPost("encryption-requests")]
    public async Task<ActionResult<SirenEntity<OpenedEncryptionRequestProperties>>> OpenRequest(
        [FromBody] EncryptionRequestOpenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await encryptionRequests.OpenAsync(Helper, request.Code, cancellationToken);
        return result.Value is { } opened ? Ok(Resources.Opened(opened)) : Refused(result.Outcome);
    }

    [HttpPost("encryption-requests/{encryptionRequestId:guid}/approval")]
    public async Task<ActionResult<SirenEntity<EncryptionApprovalProperties>>> Approve(
        Guid encryptionRequestId,
        [FromBody] EncryptionApprovalRequest request,
        CancellationToken cancellationToken)
    {
        var result = await encryptionRequests.ApproveAsync(
            Helper, request.RequestId, encryptionRequestId, request.Level, cancellationToken);
        return result.Value is { } approval ? Ok(Resources.Approved(approval)) : Refused(result.Outcome);
    }

    private ObjectResult Refused(EncryptionOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, EncryptionErrors.ToApiException(outcome));
}
