using Microsoft.AspNetCore.SignalR;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.PlayerLive;

/// <summary>
/// The character session rules of <see cref="CharacterSessionFilter"/> for live connections: the device is registered,
/// the session is current on it, and the device still opens the session's network. Unlike the filter it changes
/// nothing: the next API request ends the session and clears the cookies.
/// </summary>
public sealed class PlayerSessionCheck(IDeviceAccessService deviceAccess, ICharacterSessionService characterSessions)
{
    /// <returns>The connection to keep, or <see langword="null"/> when the request has no current session.</returns>
    public async Task<PlayerConnection?> ConnectAsync(HubCallerContext context, HttpRequest request,
        CancellationToken cancellationToken)
    {
        var deviceSecret = DeviceCookie.Read(request);
        var sessionToken = CharacterSessionCookie.Read(request);
        return await CurrentAsync(deviceSecret, sessionToken, cancellationToken) is { } current
            ? new PlayerConnection(context, deviceSecret, sessionToken, current.Session.CharacterId, current.Network.NetworkId)
            : null;
    }

    /// <summary>Whether the session the connection was opened with is still current.</summary>
    public async Task<bool> IsCurrentAsync(PlayerConnection connection, CancellationToken cancellationToken) =>
        await CurrentAsync(connection.DeviceSecret, connection.SessionToken, cancellationToken) is { } current &&
        current.Session.CharacterId == connection.CharacterId && current.Network.NetworkId == connection.NetworkId;

    private async Task<CurrentCharacterSession?> CurrentAsync(string? deviceSecret, string? sessionToken,
        CancellationToken cancellationToken)
    {
        if (await deviceAccess.FindDeviceAsync(deviceSecret, cancellationToken) is not { } device ||
            await characterSessions.FindAsync(sessionToken, device.DeviceId, cancellationToken) is not { } session)
        {
            return null;
        }

        var access = await deviceAccess.OpenNetworkAsync(deviceSecret, session.NetworkId, cancellationToken);
        return access is { Status: DeviceNetworkStatus.Allowed, Network: { } network }
            ? new CurrentCharacterSession(device, session, network)
            : null;
    }
}
