using Microsoft.AspNetCore.SignalR;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <summary>Sends each notice to every connection of <see cref="HackingPlugHub"/>, which only readers and administrators can open.</summary>
public sealed class SignalRHackingPlugNotifications(IHubContext<HackingPlugHub> hub) : IHackingPlugNotifications
{
    public Task PlugsChangedAsync(CancellationToken cancellationToken) =>
        hub.Clients.All.SendAsync(HackingPlugHub.PlugsChangedMethod, cancellationToken);
}
