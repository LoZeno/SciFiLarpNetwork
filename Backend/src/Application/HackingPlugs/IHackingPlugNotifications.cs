namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <summary>
/// Tells live clients that plugs were made, changed, printed, archived or used. Delivery is best effort: a client reloads
/// after reconnecting.
/// </summary>
public interface IHackingPlugNotifications
{
    Task PlugsChangedAsync(CancellationToken cancellationToken);
}
