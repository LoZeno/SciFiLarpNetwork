using System.Security.Cryptography;
using System.Text;
using SciFiLarpNetwork.Backend.Application.Devices;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Counts requests per device, while terminals behind one venue address do not share a limit. A request without a device
/// cookie is counted by client address.
/// </summary>
internal static class DeviceRateLimitSource
{
    /// <summary>The device secret is hashed, so the limiter never holds it.</summary>
    public static string PartitionKey(HttpContext httpContext) =>
        DeviceCookie.Read(httpContext.Request) is { Length: > 0 } secret
            ? $"device:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)))}"
            : $"address:{RateLimitRejections.ClientAddress(httpContext)}";

    /// <summary>Names the registered device in the warning, so an operator behind one venue address can tell which
    /// terminal sends too much.</summary>
    public static async Task<string> DescribeAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        var address = RateLimitRejections.ClientAddress(httpContext);
        var device = await httpContext.RequestServices.GetRequiredService<IDeviceAccessService>()
            .FindDeviceAsync(DeviceCookie.Read(httpContext.Request), cancellationToken);
        return device is null ? address : $"device \"{device.Name}\" at {address}";
    }
}
