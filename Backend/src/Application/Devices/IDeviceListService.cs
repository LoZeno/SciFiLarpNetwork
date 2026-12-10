namespace SciFiLarpNetwork.Backend.Application.Devices;

public interface IDeviceListService
{
    /// <summary>Every registered device, in name order.</summary>
    Task<IReadOnlyList<RegisteredDevice>> GetDevicesAsync(CancellationToken cancellationToken = default);
}
