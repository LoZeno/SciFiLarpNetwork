namespace SciFiLarpNetwork.Management.Api.Players.Refusals;

/// <summary>A prerequisite the character does not meet.</summary>
/// <param name="Kind"><c>skill</c>, <c>talent</c>, <c>species</c>, or <c>characterType</c>.</param>
/// <param name="AnyOf">The names of the entries; having any one of them meets the prerequisite.</param>
public sealed record UnmetRequirement(string Kind, IReadOnlyList<string> AnyOf);
