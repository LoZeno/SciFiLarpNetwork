namespace SciFiLarpNetwork.Backend.Application.Players.Refusals;

/// <summary>A skill or talent a refused character change is about.</summary>
/// <param name="UnmetRequirements">
/// The prerequisites it does not meet after the change, or only those the change breaks when it removes something the
/// entry needs; empty when the change is refused for another reason.
/// </param>
public sealed record AffectedEntry(
    RefusalEntryKind Kind,
    Guid EntryId,
    string Name,
    IReadOnlyList<UnmetRequirement> UnmetRequirements);
