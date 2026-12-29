using Marten;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Items.ItemDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// The datapads that workbench products become (SPEC-72). Both changes are only added to the session, so they commit with
/// the change of the product. A name or access code taken meanwhile breaks a unique index: the caller then runs again.
/// </summary>
internal static class WorkbenchDatapads
{
    /// <summary>How many numbered names are looked up at once.</summary>
    private const int NameBatch = 100;

    extension(IDocumentSession session)
    {
        /// <summary>Starts an empty, read-write datapad at level 0 for each product, named and described after its item.</summary>
        /// <returns>The new datapads, in the order of <paramref name="products"/>.</returns>
        public async Task<IReadOnlyList<DatapadDocument>> StartEmptyDatapadsAsync(
            IReadOnlyList<WorkbenchProductDocument> products,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            var items = (await session.LoadManyAsync<ItemDocument>(
                    cancellationToken, [.. products.Select(product => product.SubjectId).Distinct()]))
                .ToDictionary(item => item.Id);
            var chosenNames = new HashSet<string>(StringComparer.Ordinal);
            var datapads = new List<DatapadDocument>();
            foreach (var product in products)
            {
                var item = items[product.SubjectId];
                var name = await session.FirstFreeNameAsync(item.Name, chosenNames, cancellationToken);
                var normalizedName = CatalogNames.Normalize(name);
                chosenNames.Add(normalizedName);
                var created = new DatapadCreated(Guid.NewGuid(), name, normalizedName, item.Description,
                    DatapadAccessCodes.NewCode(), HackingDifficulty: 0, IsReadWrite: true, now, product.Id);
                session.Events.StartStream<DatapadDocument>(created.DatapadId, created);
                datapads.Add(DatapadDocument.New(created, version: 1));
            }

            return datapads;
        }

        /// <summary>Archives the datapad of a cancelled product and changes its access code, so the printed one opens nothing.</summary>
        public async Task RetireDatapadAsync(Guid datapadId, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
            var datapad = stream.Aggregate
                          ?? throw new InvalidOperationException($"The datapad {datapadId} of a printed product is missing.");
            stream.AppendOne(new DatapadDetailsChanged(datapadId, datapad.Name, datapad.NormalizedName, datapad.Description,
                DatapadAccessCodes.NewCode(), datapad.HackingDifficulty, datapad.IsReadWrite, now));
            if (!datapad.IsArchived)
            {
                stream.AppendOne(new DatapadArchived(datapadId, now));
            }
        }

        /// <param name="chosenNames">The normalized names this print already gives to other datapads.</param>
        private async Task<string> FirstFreeNameAsync(string itemName, HashSet<string> chosenNames,
            CancellationToken cancellationToken)
        {
            for (var first = 1; ; first += NameBatch)
            {
                var candidates = Enumerable.Range(first, NameBatch)
                    .Select(number => EmptyDatapadNames.Numbered(itemName, number))
                    .Select(name => (Name: name, Normalized: CatalogNames.Normalize(name)))
                    .ToArray();
                string[] normalizedNames = [.. candidates.Select(candidate => candidate.Normalized)];
                var usedNames = await session.Query<DatapadDocument>()
                    .Where(datapad => datapad.NormalizedName.IsOneOf(normalizedNames))
                    .Select(datapad => datapad.NormalizedName)
                    .ToListAsync(cancellationToken);
                if (candidates.FirstOrDefault(candidate =>
                        !chosenNames.Contains(candidate.Normalized) && !usedNames.Contains(candidate.Normalized)).Name is { } free)
                {
                    return free;
                }
            }
        }
    }
}
