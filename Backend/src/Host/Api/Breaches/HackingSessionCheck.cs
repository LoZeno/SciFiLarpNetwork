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
    ICharacterSessionService characterSessions,
    CharacterSessionCheck characterSessionCheck)
{
    /// <summary>
    /// The request may come from the hacking access, or from a signed-in character with an open remote breach (SPEC-50).
    /// </summary>
    /// <returns>The session, or the error that refuses the request.</returns>
    public async Task<(CurrentHackingSession? Current, ApiException? Refusal)> RunAsync(HttpContext httpContext)
    {
        if (await FindDeviceAsync(httpContext) is not { } device)
        {
            return (null, DeviceErrors.NotRegistered());
        }

        var current = await FindAtHackingAccessAsync(httpContext, device) ?? await FindRemoteAsync(httpContext, device);
        return current is null ? (null, BreachErrors.Ended()) : (current, null);
    }

    /// <summary>As <see cref="RunAsync"/>, but only for a hacker who came through the hacking access.</summary>
    public async Task<(CurrentHackingSession? Current, ApiException? Refusal)> RunAtHackingAccessAsync(HttpContext httpContext)
    {
        if (await FindDeviceAsync(httpContext) is not { } device)
        {
            return (null, DeviceErrors.NotRegistered());
        }

        return await FindAtHackingAccessAsync(httpContext, device) is { } current
            ? (current, null)
            : (null, BreachErrors.Ended());
    }

    private async Task<DeviceSummary?> FindDeviceAsync(HttpContext httpContext)
    {
        if (await deviceAccess.FindDeviceAsync(DeviceCookie.Read(httpContext.Request), httpContext.RequestAborted)
            is { } device)
        {
            DeviceCookie.Renew(httpContext);
            return device;
        }

        DeviceCookie.Clear(httpContext);
        CharacterSessionCookie.Clear(httpContext);
        HackingSessionCookie.Clear(httpContext);
        return null;
    }

    private async Task<CurrentHackingSession?> FindAtHackingAccessAsync(HttpContext httpContext, DeviceSummary device)
    {
        var cancellationToken = httpContext.RequestAborted;
        if (await hackingSessions.FindAsync(HackingSessionCookie.Read(httpContext.Request), device.DeviceId,
                cancellationToken) is { } session)
        {
            var access = await deviceAccess.OpenNetworkAsync(
                DeviceCookie.Read(httpContext.Request), session.NetworkId, cancellationToken);
            if (access is { Status: DeviceNetworkStatus.Allowed, Network: { } network })
            {
                return new CurrentHackingSession(device, session, network);
            }

            await characterSessions.EndDeviceSessionsAsync(
                device.DeviceId, CharacterSessionEndReason.NetworkClosed, cancellationToken);
        }

        HackingSessionCookie.Clear(httpContext);
        return null;
    }

    private async Task<CurrentHackingSession?> FindRemoteAsync(HttpContext httpContext, DeviceSummary device) =>
        CharacterSessionCookie.Read(httpContext.Request) is not null
        && await characterSessionCheck.RunAsync(httpContext, device) is { } signedIn
        && await hackingSessions.FindRemoteAsync(signedIn.Session.SessionId, isContact: true, httpContext.RequestAborted)
            is { } remote
            ? new CurrentHackingSession(device, remote.Session, remote.Network)
            : null;
}
