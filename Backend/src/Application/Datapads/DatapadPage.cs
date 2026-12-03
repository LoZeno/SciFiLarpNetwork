namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="PageCount">The number of pages; at least 1, so an empty result still has one empty page.</param>
public sealed record DatapadPage(IReadOnlyList<DatapadSummary> Items, int PageNumber, int PageCount, long TotalCount);
