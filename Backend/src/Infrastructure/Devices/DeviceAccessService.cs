using Marten;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

internal sealed class DeviceAccessService(AttributedSessionFactory sessions) : IDeviceAccessService
{
    /// <summary>Longer than any secret the server issues; longer input is not hashed.</summary>
    private const int MaximumSecretLength = 128;

    public async Task<DeviceSummary?> FindDeviceAsync(string? secret, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return (await FindAsync(query, secret, cancellationToken))?.ToSummary();
    }

    public async Task<DeviceNetworkAccess> OpenNetworkAsync(
        string? secret,
        Guid networkId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await FindAsync(query, secret, cancellationToken) is not { } device)
        {
            return new DeviceNetworkAccess(DeviceNetworkStatus.DeviceNotRegistered, null, null);
        }

        var network = device.NetworkIds.Contains(networkId)
            ? await query.LoadAsync<NetworkDocument>(networkId, cancellationToken)
            : null;
        return network is { IsEnabled: true }
            ? new DeviceNetworkAccess(DeviceNetworkStatus.Allowed, device.ToSummary(), network.ToSummary())
            : new DeviceNetworkAccess(DeviceNetworkStatus.NetworkNotAllowed, device.ToSummary(), null);
    }

    private static async Task<DeviceDocument?> FindAsync(
        IQuerySession query,
        string? secret,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(secret) || secret.Length > MaximumSecretLength)
        {
            return null;
        }

        var hash = SecretTokens.HashSecret(secret);
        var deviceId = await query.Query<DeviceSecretDocument>()
            .Where(document => document.SecretHash == hash)
            .Select(document => document.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return deviceId == Guid.Empty ? null : await query.LoadAsync<DeviceDocument>(deviceId, cancellationToken);
    }
}
