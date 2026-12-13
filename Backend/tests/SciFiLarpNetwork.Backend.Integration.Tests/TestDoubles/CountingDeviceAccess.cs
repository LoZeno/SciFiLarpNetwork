using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;

namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

/// <summary>Counts device lookups by secret, around the registered <see cref="IDeviceAccessService"/>.</summary>
public sealed class CountingDeviceAccess
{
    private int finds;

    public int Finds => Volatile.Read(ref finds);

    public void Decorate(IServiceCollection services)
    {
        var registered = services.Last(descriptor => descriptor.ServiceType == typeof(IDeviceAccessService));
        services.Remove(registered);
        services.AddSingleton<IDeviceAccessService>(provider => new Counter(
            (IDeviceAccessService)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!), this));
    }

    private sealed class Counter(IDeviceAccessService inner, CountingDeviceAccess counts) : IDeviceAccessService
    {
        public Task<DeviceSummary?> FindDeviceAsync(string? secret, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref counts.finds);
            return inner.FindDeviceAsync(secret, cancellationToken);
        }

        public Task<DeviceNetworkAccess> OpenNetworkAsync(
            string? secret,
            Guid networkId,
            CancellationToken cancellationToken = default) =>
            inner.OpenNetworkAsync(secret, networkId, cancellationToken);
    }
}
