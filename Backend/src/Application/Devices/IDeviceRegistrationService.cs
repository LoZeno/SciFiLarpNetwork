namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <summary>
/// Registers devices, changes their networks and unregisters them. Networks named in a command must exist and be
/// enabled; a device keeps the disabled networks already on its list.
/// </summary>
public interface IDeviceRegistrationService
{
    /// <summary>Registers a new device and creates its secret.</summary>
    Task<DeviceRegistrationResult> RegisterAsync(
        string name,
        IReadOnlyList<Guid> networkIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the device's enabled networks with <paramref name="networkIds"/> if the device is still at
    /// <paramref name="expectedVersion"/>; otherwise reports <see cref="DeviceOutcome.StaleVersion"/>. The device keeps
    /// its name, its secret and its disabled networks.
    /// </summary>
    Task<DeviceResult> ChangeNetworksAsync(
        Guid deviceId,
        long expectedVersion,
        IReadOnlyList<Guid> networkIds,
        CancellationToken cancellationToken = default);

    /// <summary>Removes the device: its secret stops working at once and its name is free again.</summary>
    Task<DeviceOutcome> UnregisterAsync(Guid deviceId, CancellationToken cancellationToken = default);
}
