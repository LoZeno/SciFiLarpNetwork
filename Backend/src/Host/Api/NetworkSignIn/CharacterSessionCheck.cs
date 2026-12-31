using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// The check of a character session on every request (SPEC-43). A session that no longer passes is ended, and its cookie
/// cleared.
/// </summary>
internal sealed class CharacterSessionCheck(
    IDeviceAccessService deviceAccess,
    ICharacterSessionService characterSessions)
{
    /// <returns>The session, or the error that refuses the request.</returns>
    public async Task<(CurrentCharacterSession? Current, ApiException? Refusal)> RunAsync(HttpContext httpContext)
    {
        if (await deviceAccess.FindDeviceAsync(DeviceCookie.Read(httpContext.Request), httpContext.RequestAborted)
            is not { } device)
        {
            DeviceCookie.Clear(httpContext);
            CharacterSessionCookie.Clear(httpContext);
            return (null, DeviceErrors.NotRegistered());
        }

        DeviceCookie.Renew(httpContext);
        return await RunAsync(httpContext, device) is { } current ? (current, null) : (null, NetworkSignInErrors.Ended());
    }

    /// <param name="device">The device of the request, already found by its cookie.</param>
    /// <returns><see langword="null"/> when nobody is signed in on the device.</returns>
    public async Task<CurrentCharacterSession?> RunAsync(HttpContext httpContext, DeviceSummary device)
    {
        var cancellationToken = httpContext.RequestAborted;
        if (await characterSessions.FindAsync(CharacterSessionCookie.Read(httpContext.Request), device.DeviceId,
                cancellationToken) is { } session)
        {
            var access = await deviceAccess.OpenNetworkAsync(
                DeviceCookie.Read(httpContext.Request), session.NetworkId, cancellationToken);
            if (access is { Status: DeviceNetworkStatus.Allowed, Network: { } network })
            {
                return new CurrentCharacterSession(device, session, network);
            }

            await characterSessions.EndDeviceSessionsAsync(
                device.DeviceId, CharacterSessionEndReason.NetworkClosed, cancellationToken);
        }

        CharacterSessionCookie.Clear(httpContext);
        return null;
    }
}
