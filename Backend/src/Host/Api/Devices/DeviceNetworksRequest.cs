using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="Version">The device version the change is based on; a stale version is rejected.</param>
/// <param name="NetworkIds">The enabled networks the device may open; at least one. Disabled networks already on the
/// device's list stay on it.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeviceNetworksRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Required] IReadOnlyList<Guid> NetworkIds);
