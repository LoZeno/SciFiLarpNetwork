using SciFiLarpNetwork.Backend.Application.Players.Refusals;

namespace SciFiLarpNetwork.Backend.Api.ErrorResponses;

/// <param name="AffectedEntries">The skills and talents a refused character change is about.</param>
public sealed record ApiErrorProperties(
    string Code,
    string Title,
    string Detail,
    string TraceId,
    int Status,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Errors,
    IReadOnlyList<AffectedEntry>? AffectedEntries = null);
