using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

internal static class WorkbenchProductNames
{
    extension(IQuerySession session)
    {
        /// <returns>The current names of what was made, by subject.</returns>
        public async Task<IReadOnlyDictionary<Guid, string>> LoadProductNamesAsync(
            IReadOnlyList<WorkbenchProductDocument> products,
            CancellationToken cancellationToken)
        {
            var names = new Dictionary<Guid, string>();
            foreach (var ofOneKind in products.GroupBy(product => product.SubjectKind))
            {
                Guid[] subjectIds = [.. ofOneKind.Select(product => product.SubjectId).Distinct()];
                foreach (var (subjectId, name) in await WorkbenchCatalogs.Of(ofOneKind.Key)
                             .LoadNamesAsync(session, subjectIds, cancellationToken))
                {
                    names[subjectId] = name;
                }
            }

            return names;
        }
    }
}
