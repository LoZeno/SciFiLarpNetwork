using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// The datapads a character may use. An opening works only for the session that made it, and only while its card is active
/// or its access code is the datapad's current one.
/// </summary>
internal static class DatapadReads
{
    extension(IQuerySession session)
    {
        /// <returns><see langword="null"/> when the opening does not work, or no longer does.</returns>
        public async Task<DatapadDocument?> FindOpenedDatapadAsync(Guid characterSessionId, Guid openingId,
            CancellationToken cancellationToken)
        {
            var opening = await session.LoadAsync<DatapadOpeningDocument>(openingId, cancellationToken);
            return opening is not null && opening.CharacterSessionId == characterSessionId
                ? await session.FindWorkingDatapadAsync(KeyOf(opening), cancellationToken)
                : null;
        }

        /// <returns><see langword="null"/> when the card is deactivated or the access code was changed.</returns>
        public async Task<DatapadDocument?> FindWorkingDatapadAsync(DatapadKey key, CancellationToken cancellationToken) =>
            (await session.LoadWorkingAsync([key], cancellationToken)).SingleOrDefault();

        /// <returns>Each datapad of the session's openings that still work, once.</returns>
        public async Task<IReadOnlyList<DatapadDocument>> ListOpenedDatapadsAsync(Guid characterSessionId,
            CancellationToken cancellationToken) =>
            await session.LoadWorkingAsync(
                [
                    .. (await session.Query<DatapadOpeningDocument>()
                        .Where(opening => opening.CharacterSessionId == characterSessionId)
                        .ToListAsync(cancellationToken)).Select(KeyOf)
                ],
                cancellationToken);

        public async Task<DatapadAccess> LoadAccessAsync(Guid characterId, DatapadDocument datapad, DateTimeOffset now,
            CancellationToken cancellationToken) =>
            new(characterId,
                datapad,
                await session.LoadAsync<DatapadAccessDocument>(DatapadAccess.StreamId(characterId, datapad.Id),
                    cancellationToken),
                now);

        private async Task<IReadOnlyList<DatapadDocument>> LoadWorkingAsync(IReadOnlyList<DatapadKey> keys,
            CancellationToken cancellationToken)
        {
            Guid[] copyIds = [.. keys.Select(key => key.CopyId).OfType<Guid>().Distinct()];
            var activeCopyIds = (await session.LoadManyAsync<CopyDocument>(cancellationToken, copyIds))
                .Where(copy => copy.IsActive).Select(copy => copy.Id).ToHashSet();
            Guid[] datapadIds = [.. keys.Select(key => key.DatapadId).Distinct()];
            var keysOf = keys.ToLookup(key => key.DatapadId);
            return
            [
                .. (await session.LoadManyAsync<DatapadDocument>(cancellationToken, datapadIds))
                    .Where(datapad => keysOf[datapad.Id].Any(key => key.CopyId is { } copyId
                        ? activeCopyIds.Contains(copyId)
                        : key.AccessCode == datapad.AccessCode))
            ];
        }
    }

    private static DatapadKey KeyOf(DatapadOpeningDocument opening) =>
        new(opening.DatapadId, opening.AccessCode, opening.CopyId);
}
