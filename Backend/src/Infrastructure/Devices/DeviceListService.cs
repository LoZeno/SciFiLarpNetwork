using Marten;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

internal sealed class DeviceListService(AttributedSessionFactory sessions) : IDeviceListService
{
    public async Task<IReadOnlyList<RegisteredDevice>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var devices = await query.Query<DeviceDocument>().ToListAsync(cancellationToken);
        var names = await AdministratorNames.LoadAsync(query, devices.Select(device => device.RegisteredBy),
            cancellationToken);
        return
        [
            .. devices
                .OrderBy(device => device.Name, StringComparer.CurrentCulture)
                .Select(device => new RegisteredDevice(
                    device.Id,
                    device.Name,
                    device.NetworkIds,
                    device.RegisteredAtUtc,
                    names.Describe(device.RegisteredBy),
                    device.Version))
        ];
    }
}
