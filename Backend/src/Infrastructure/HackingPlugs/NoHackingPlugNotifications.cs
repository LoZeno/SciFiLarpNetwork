using SciFiLarpNetwork.Backend.Application.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <summary>Used when the host publishes no live updates, for example outside the web host.</summary>
internal sealed class NoHackingPlugNotifications : IHackingPlugNotifications
{
    public Task PlugsChangedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
