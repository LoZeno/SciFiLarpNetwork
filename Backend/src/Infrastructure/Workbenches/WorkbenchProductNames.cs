using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

internal static class WorkbenchProductNames
{
    extension(IQuerySession session)
    {
        /// <returns>The current names of what was made, by subject.</returns>
        public async Task<IReadOnlyDictionary<Guid, string>> LoadProductNamesAsync(
            IReadOnlyList<WorkbenchProductDocument> products,
            CancellationToken cancellationToken) =>
            products.Count == 0
                ? new Dictionary<Guid, string>()
                : (await session.LoadManyAsync<SubstanceDocument>(
                    cancellationToken, [.. products.Select(product => product.SubjectId).Distinct()]))
                .ToDictionary(substance => substance.Id, substance => substance.Name);
    }
}
