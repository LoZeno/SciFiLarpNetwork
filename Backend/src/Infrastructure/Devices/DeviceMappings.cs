using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

internal static class DeviceMappings
{
    extension(DeviceDocument device)
    {
        public DeviceSummary ToSummary() => new(device.Id, device.Name, device.NetworkIds, device.Version);
    }
}
