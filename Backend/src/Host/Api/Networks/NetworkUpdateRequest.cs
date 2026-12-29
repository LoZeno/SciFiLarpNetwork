using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Networks;

namespace SciFiLarpNetwork.Backend.Api.Networks;

/// <param name="Version">The network version the edit is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NetworkUpdateRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Required] string Name,
    string? Description,
    [property: JsonRequired] NetworkTheme Theme,
    [property: JsonRequired] int ProtectionLevel)
{
    public NetworkDefinition ToDefinition() => new(Name, Description, Theme, ProtectionLevel);
}
