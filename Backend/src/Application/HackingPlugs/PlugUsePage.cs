namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <param name="Uses">The newest use first.</param>
public sealed record PlugUsePage(IReadOnlyList<PlugUseSummary> Uses, int PageNumber, int PageCount, long TotalCount)
{
    public const int PageSize = 50;
}
