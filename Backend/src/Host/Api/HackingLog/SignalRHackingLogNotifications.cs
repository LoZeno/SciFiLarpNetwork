using Microsoft.AspNetCore.SignalR;
using SciFiLarpNetwork.Backend.Application.HackingLog;

namespace SciFiLarpNetwork.Backend.Api.HackingLog;

/// <summary>Sends each notice to every connection of <see cref="HackingLogHub"/>, which only readers and administrators can open.</summary>
public sealed class SignalRHackingLogNotifications(IHubContext<HackingLogHub> hub) : IHackingLogNotifications
{
    public Task EntriesAddedAsync(CancellationToken cancellationToken) =>
        hub.Clients.All.SendAsync(HackingLogHub.EntriesAddedMethod, cancellationToken);
}
