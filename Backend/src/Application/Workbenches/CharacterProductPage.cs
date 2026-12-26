namespace SciFiLarpNetwork.Backend.Application.Workbenches;

public sealed record CharacterProductPage(
    IReadOnlyList<CharacterProduct> Products,
    int PageNumber,
    int PageCount,
    long TotalCount)
{
    public const int PageSize = 20;
}
