namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <summary>Finds the registered device a device secret belongs to, and checks which networks it may open.</summary>
public interface IDeviceAccessService
{
    /// <returns>The device, or <see langword="null"/> when the secret is missing, unknown or removed.</returns>
    Task<DeviceSummary?> FindDeviceAsync(string? secret, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens <paramref name="networkId"/> for the device: the network must be on the device's list and enabled.
    /// </summary>
    Task<DeviceNetworkAccess> OpenNetworkAsync(
        string? secret,
        Guid networkId,
        CancellationToken cancellationToken = default);
}
