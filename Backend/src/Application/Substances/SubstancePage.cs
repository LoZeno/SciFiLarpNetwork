namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <param name="PageCount">The number of pages; at least 1, so an empty result still has one empty page.</param>
public sealed record SubstancePage(IReadOnlyList<SubstanceSummary> Substances, int PageNumber, int PageCount, long TotalCount);
