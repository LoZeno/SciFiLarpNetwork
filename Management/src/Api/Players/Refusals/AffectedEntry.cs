namespace SciFiLarpNetwork.Management.Api.Players.Refusals;

/// <summary>A skill or talent a refused character change is about.</summary>
/// <param name="UnmetRequirements">Empty when the change is refused for another reason than prerequisites.</param>
public sealed record AffectedEntry(Guid EntryId, string Name, IReadOnlyList<UnmetRequirement> UnmetRequirements);
