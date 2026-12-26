using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Encryption;

/// <summary>
/// The signed-in character's own encryption requests (WEBFORM-22). Storage and messages create them; helpers reach them
/// through the Computer screen.
/// </summary>
[ApiController]
[Route("api/v1/device/encryption-requests/{encryptionRequestId:guid}")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class EncryptionRequestsController(IEncryptionRequestService encryptionRequests, IApplicationText text)
    : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<EncryptionRequestProperties>>> GetRequest(Guid encryptionRequestId,
        CancellationToken cancellationToken)
    {
        var result = await encryptionRequests.GetAsync(HttpContext.EncryptionOwner, encryptionRequestId, cancellationToken);
        return result.Value is { } request
            ? Ok(new EncryptionRequestResources(text, Request.PathBase).Request(request))
            : DeviceErrorResults.Create(HttpContext, EncryptionErrors.ToApiException(result.Outcome));
    }

    /// <summary>The owner closed the pop-over. It succeeds when the request is already over, so sending it again is safe.</summary>
    [HttpDelete]
    public async Task<IActionResult> Cancel(Guid encryptionRequestId, CancellationToken cancellationToken)
    {
        await encryptionRequests.CancelAsync(HttpContext.EncryptionOwner, encryptionRequestId, cancellationToken);
        return NoContent();
    }
}
