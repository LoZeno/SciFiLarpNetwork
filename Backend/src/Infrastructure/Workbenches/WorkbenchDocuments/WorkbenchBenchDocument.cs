namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

/// <summary>A character's latest attempt at any workbench.</summary>
/// <param name="RecentStarts">When the character's latest attempts started, oldest first, for the limit of starts.</param>
public sealed record WorkbenchBenchDocument(Guid Id, Guid LatestAttemptId, IReadOnlyList<DateTimeOffset> RecentStarts);
