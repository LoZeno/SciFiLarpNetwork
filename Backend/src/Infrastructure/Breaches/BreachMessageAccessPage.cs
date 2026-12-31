namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>One page of a view of an open inbox, as a hacker meets it now.</summary>
internal sealed record BreachMessageAccessPage(
    ReachableNode Node,
    IReadOnlyList<BreachMessageAccess> Messages,
    int PageNumber,
    int PageCount,
    long TotalCount);
