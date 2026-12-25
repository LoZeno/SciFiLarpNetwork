namespace SciFiLarpNetwork.Backend.Application.Workbenches;

public sealed record WorkbenchProductPage(
    IReadOnlyList<WorkbenchProductSummary> Products,
    int PageNumber,
    int PageCount,
    long TotalCount);
