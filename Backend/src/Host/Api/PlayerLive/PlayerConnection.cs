using Microsoft.AspNetCore.SignalR;

namespace SciFiLarpNetwork.Backend.Api.PlayerLive;

/// <summary>
/// An open player connection, with the cookie values it was opened with, so its session can be checked again without a
/// request.
/// </summary>
public sealed record PlayerConnection(
    HubCallerContext Context,
    string? DeviceSecret,
    string? SessionToken,
    Guid CharacterId,
    Guid NetworkId);
