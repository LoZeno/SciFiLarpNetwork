using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <param name="PlugId">Chosen by the client; sending the same creation again makes no second plug.</param>
/// <param name="Level">Only for a guarantee plug.</param>
/// <param name="BoostLevels">Only for a boost plug.</param>
/// <param name="CeilingDifficulty">Only for a boost plug.</param>
/// <param name="RemainingUses">Left out for a permanent plug.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HackingPlugCreateRequest(
    [property: JsonRequired] Guid PlugId,
    [Required] string Name,
    [property: JsonRequired] PlugKind Kind,
    int? Level,
    decimal? BoostLevels,
    int? CeilingDifficulty,
    [property: JsonRequired] PlugUsageMode UsageMode,
    int? RemainingUses);
