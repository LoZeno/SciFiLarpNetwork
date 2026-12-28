using SciFiLarpNetwork.Backend.Application.HackingLog;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingLog;

/// <summary>Used when the host publishes no live updates, for example outside the web host.</summary>
internal sealed class NoHackingLogNotifications : IHackingLogNotifications
{
    public Task EntriesAddedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
