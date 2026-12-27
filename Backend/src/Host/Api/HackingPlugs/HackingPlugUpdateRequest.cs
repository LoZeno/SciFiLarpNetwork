using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <param name="Version">The plug version the edit is based on; a stale version is rejected.</param>
/// <param name="Level">Only for a guarantee plug.</param>
/// <param name="BoostLevels">Only for a boost plug.</param>
/// <param name="CeilingDifficulty">Only for a boost plug.</param>
/// <param name="RemainingUses">Left out for a permanent plug.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingPlugUpdateRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Required] string Name,
    [property: JsonRequired] PlugKind Kind,
    int? Level,
    decimal? BoostLevels,
    int? CeilingDifficulty,
    [property: JsonRequired] PlugUsageMode UsageMode,
    int? RemainingUses);
