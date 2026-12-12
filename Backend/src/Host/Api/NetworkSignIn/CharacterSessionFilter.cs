using Microsoft.AspNetCore.Mvc.Filters;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

internal sealed class CharacterSessionFilter(
    IDeviceAccessService deviceAccess,
    ICharacterSessionService characterSessions) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        var cancellationToken = httpContext.RequestAborted;
        var secret = DeviceCookie.Read(httpContext.Request);
        var device = await deviceAccess.FindDeviceAsync(secret, cancellationToken);
        if (device is null)
        {
            DeviceCookie.Clear(httpContext);
            CharacterSessionCookie.Clear(httpContext);
            context.Result = DeviceErrorResults.Create(httpContext, DeviceErrors.NotRegistered());
            return;
        }

        DeviceCookie.Renew(httpContext);
        var session = await characterSessions.FindAsync(
            CharacterSessionCookie.Read(httpContext.Request), device.DeviceId, cancellationToken);
        var access = session is null
            ? null
            : await deviceAccess.OpenNetworkAsync(secret, session.NetworkId, cancellationToken);
        if (session is null || access is not { Status: DeviceNetworkStatus.Allowed, Network: { } network })
        {
            if (session is not null)
            {
                await characterSessions.EndDeviceSessionsAsync(
                    device.DeviceId, CharacterSessionEndReason.NetworkClosed, cancellationToken);
            }

            CharacterSessionCookie.Clear(httpContext);
            context.Result = DeviceErrorResults.Create(httpContext, NetworkSignInErrors.Ended());
            return;
        }

        httpContext.Features.Set(new CurrentCharacterSession(device, session, network));
        await next();
    }
}
