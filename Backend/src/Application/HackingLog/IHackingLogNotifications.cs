namespace SciFiLarpNetwork.Backend.Application.HackingLog;

/// <summary>Tells live clients that the hacking log has new entries. Delivery is best effort: a client reloads after
/// reconnecting.</summary>
public interface IHackingLogNotifications
{
    Task EntriesAddedAsync(CancellationToken cancellationToken);
}
