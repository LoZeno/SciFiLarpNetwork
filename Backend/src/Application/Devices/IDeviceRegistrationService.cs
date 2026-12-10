namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <summary>
/// Registers devices with one-time registration codes, changes their networks and unregisters them. Networks named in
/// a command must exist and be enabled; a device keeps the disabled networks already on its list.
/// </summary>
public interface IDeviceRegistrationService
{
    /// <summary>
    /// Registers a new device named <paramref name="name"/> for the networks of <paramref name="code"/> that are still
    /// enabled, creates its secret, and uses the code up in the same transaction. The registration is recorded under
    /// the administrator who issued the code. Case, spaces and dashes in <paramref name="code"/> are ignored.
    /// </summary>
    Task<DeviceRegistrationResult> RegisterAsync(
        string code,
        string name,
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
