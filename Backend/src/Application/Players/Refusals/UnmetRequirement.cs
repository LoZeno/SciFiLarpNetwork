namespace SciFiLarpNetwork.Backend.Application.Players.Refusals;

/// <summary>A prerequisite the character does not meet.</summary>
/// <param name="AnyOf">The names of the entries, in name order; having any one of them meets the prerequisite.</param>
public sealed record UnmetRequirement(RefusalEntryKind Kind, IReadOnlyList<string> AnyOf);
