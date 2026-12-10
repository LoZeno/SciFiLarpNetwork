using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="Version">The version the rename is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceTypeRenameRequest([Range(1, long.MaxValue)][property: JsonRequired] long Version, [Required] string Name);
