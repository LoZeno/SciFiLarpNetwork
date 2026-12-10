using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="Name">The device name, 1–64 characters after trimming, unique among registered devices.</param>
/// <param name="NetworkIds">The enabled networks the device may open; at least one.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeviceRegisterRequest(
    [Required] string Name,
    [Required] IReadOnlyList<Guid> NetworkIds);
