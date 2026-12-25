namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="IncludeAll">Lists every product instead of the waiting ones only.</param>
/// <param name="PickupCode">Finds the one waiting or printed product with this code, whatever
/// <paramref name="IncludeAll"/> says; blank for no search.</param>
public sealed record WorkbenchProductQuery(bool IncludeAll, string? PickupCode, int PageNumber)
{
    public const int PageSize = 50;
}
