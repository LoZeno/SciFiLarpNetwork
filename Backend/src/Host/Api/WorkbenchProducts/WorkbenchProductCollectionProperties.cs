namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <param name="IncludesAll">Whether every product is listed instead of the waiting ones only.</param>
/// <param name="PickupCode">The searched pickup code, or <see langword="null"/> when the list is not a search.</param>
public sealed record WorkbenchProductCollectionProperties(
    string Title,
    string Description,
    bool IncludesAll,
    string? PickupCode,
    int PageNumber,
    int PageCount,
    long TotalCount);
