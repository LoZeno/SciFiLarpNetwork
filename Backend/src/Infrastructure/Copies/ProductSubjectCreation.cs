using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>Adds a new subject for each workbench product to the session, which the print then commits.</summary>
/// <returns>The new subjects, in the order of <paramref name="products"/>.</returns>
internal delegate Task<IReadOnlyList<TSubject>> ProductSubjectCreation<TSubject>(
    IDocumentSession session,
    IReadOnlyList<WorkbenchProductDocument> products,
    DateTimeOffset now,
    CancellationToken cancellationToken)
    where TSubject : class;
