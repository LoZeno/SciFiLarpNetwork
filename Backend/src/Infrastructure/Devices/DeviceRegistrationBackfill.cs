using Marten;
using Microsoft.Extensions.Hosting;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

/// <summary>
/// On start, rebuilds the stored devices that do not yet hold when and by whom they were registered, from their events.
/// Devices registered before the Registered devices list was added were stored without these fields. Once every device
/// holds them, this finds nothing to do. A stored device whose events rebuild to no device is left as it is, so starting
/// never fails or deletes anything.
/// </summary>
public sealed class DeviceRegistrationBackfill(IDocumentStore store) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        var stale = await session.Query<DeviceDocument>()
            .Where(device => device.RegisteredBy == null)
            .Select(device => device.Id)
            .ToListAsync(cancellationToken);
        foreach (var deviceId in stale)
        {
            if (await session.Events.AggregateStreamAsync<DeviceDocument>(deviceId, token: cancellationToken) is { } rebuilt)
            {
                session.Store(rebuilt);
            }
        }

        await session.SaveChangesAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
