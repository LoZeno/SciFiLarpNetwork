using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The check of a hacking session on every request (SPEC-68). A session that no longer passes is ended, and its cookie
/// cleared.
/// </summary>
internal sealed class HackingSessionCheck(
    IDeviceAccessService deviceAccess,
    IHackingSessionService hackingSessions,
    ICharacterSessionService characterSessions)
{
    /// <returns>The session, or the error that refuses the request.</returns>
    public async Task<(CurrentHackingSession? Current, ApiException? Refusal)> RunAsync(HttpContext httpContext)
    {
        var cancellationToken = httpContext.RequestAborted;
        var secret = DeviceCookie.Read(httpContext.Request);
        if (await deviceAccess.FindDeviceAsync(secret, cancellationToken) is not { } device)
        {
            DeviceCookie.Clear(httpContext);
            CharacterSessionCookie.Clear(httpContext);
            HackingSessionCookie.Clear(httpContext);
            return (null, DeviceErrors.NotRegistered());
        }

        DeviceCookie.Renew(httpContext);
        var session = await hackingSessions.FindAsync(
            HackingSessionCookie.Read(httpContext.Request), device.DeviceId, cancellationToken);
        if (session is null)
        {
            HackingSessionCookie.Clear(httpContext);
            return (null, BreachErrors.Ended());
        }

        var access = await deviceAccess.OpenNetworkAsync(secret, session.NetworkId, cancellationToken);
        if (access is { Status: DeviceNetworkStatus.Allowed, Network: { } network })
        {
            return (new CurrentHackingSession(device, session, network), null);
        }

        await characterSessions.EndDeviceSessionsAsync(
            device.DeviceId, CharacterSessionEndReason.NetworkClosed, cancellationToken);
        HackingSessionCookie.Clear(httpContext);
        return (null, BreachErrors.Ended());
    }
}
