using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// Creates a character's sign-in credentials with its access code and signs it in (SPEC-45). The character comes from
/// the checked access code only. Attempts count towards the sign-in limit of the device.
/// </summary>
[ApiController]
[Route("api/v1/device/networks/{networkId:guid}/credentials")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
public sealed class SignInCredentialsController(ISignInCredentialsService credentials, IApplicationText text)
    : ControllerBase
{
    [HttpPost]
    [RequireDeviceNetwork]
    [EnableRateLimiting(NetworkSignInRateLimit.PolicyName)]
    public async Task<ActionResult<SirenEntity<SignInCredentialsProperties>>> Create(
        Guid networkId,
        [FromBody] SignInCredentialsRequest request,
        CancellationToken cancellationToken)
    {
        var access = HttpContext.Features.GetRequiredFeature<DeviceNetworkAccess>();
        var result = await credentials.CreateAsync(
            access.Device!.DeviceId, access.Network!.NetworkId, request.ToCredentials(), cancellationToken);
        if (result.SignIn is not { } signIn)
        {
            CharacterSessionCookie.Clear(HttpContext);
            return DeviceErrorResults.Create(HttpContext, NetworkSignInErrors.ToApiException(result.Outcome));
        }

        if (signIn.Refusal is null)
        {
            CharacterSessionCookie.Write(HttpContext, signIn.Token!, signIn.Session!.ExpiresAtUtc);
        }
        else
        {
            CharacterSessionCookie.Clear(HttpContext);
        }

        return StatusCode(StatusCodes.Status201Created,
            Resource(request.UserName.Trim(), signIn.Refusal, access.Network.NetworkId));
    }

    private SirenEntity<SignInCredentialsProperties> Resource(string userName, SignInRefusal? refusal, Guid networkId)
    {
        var resources = new DeviceResources(text, Request.PathBase);
        return new SirenEntity<SignInCredentialsProperties>
        {
            Class = ["sign-in-credentials"],
            Properties = new SignInCredentialsProperties(userName,
                refusal is { } reason ? NetworkSignInErrors.ToPasswordApiException(reason).Code : null),
            Links =
            [
                new SirenLink { Rel = [SirenRelations.Network], Href = resources.NetworkPath(networkId) },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = resources.CharacterSessionPath }
            ]
        };
    }
}
