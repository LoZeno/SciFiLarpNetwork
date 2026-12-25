namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <param name="IncludesAll">Whether handed-over and cancelled products are listed too.</param>
public sealed record CharacterProductCollectionProperties(bool IncludesAll, int PageNumber, int PageCount, long TotalCount);
