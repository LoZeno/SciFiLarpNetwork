using Marten;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>
/// The items or the substances, as the workbenches use them: what goes on a bench, what a mix makes, and what was made.
/// </summary>
internal interface IWorkbenchCatalog
{
    /// <returns>The names of the subjects whose cards go on a bench; a subject that never does is left out.</returns>
    Task<IReadOnlyDictionary<Guid, string>> LoadInputNamesAsync(IQuerySession session, IReadOnlyList<Guid> subjectIds,
        CancellationToken cancellationToken);

    /// <summary>Matches the mix against the recipes in force now. Archived products match nothing.</summary>
    /// <param name="subjectIds">The mixed inputs, one for each card.</param>
    Task<WorkbenchMix> MatchAsync(IQuerySession session, WorkbenchDefinition workbench, IReadOnlyList<Guid> subjectIds,
        int characterLevel, CancellationToken cancellationToken);

    /// <summary>Whether the matched product is still not archived; a change to it before the commit rejects the commit.</summary>
    Task<bool> CanStillBeMadeAsync(IDocumentSession session, Guid subjectId, CancellationToken cancellationToken);

    Task<MadeProduct> DescribeAsync(IQuerySession session, string pickupCode, Guid subjectId, CancellationToken cancellationToken);

    /// <returns>The current names of the subjects.</returns>
    Task<IReadOnlyDictionary<Guid, string>> LoadNamesAsync(IQuerySession session, IReadOnlyList<Guid> subjectIds,
        CancellationToken cancellationToken);
}
