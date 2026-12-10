using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="Code">A registration code issued in the Management application; case, spaces and dashes are ignored.</param>
/// <param name="Name">The device name, 1–64 characters after trimming, unique among registered devices.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeviceRegisterRequest(
    [Required] string Code,
    [Required] string Name);
