using Marten;
using SciFiLarpNetwork.Backend.Domain.Events.SkillEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Skills;

/// <summary>
/// The prerequisite graph of one catalog whose entries require each other through requirement groups: skills, or
/// talents. Each catalog has its own graph stream.
/// </summary>
/// <param name="streamId">The catalog's prerequisite-graph stream.</param>
/// <param name="prerequisitesOf">The prerequisite groups of a stored entry.</param>
internal sealed class PrerequisiteGraph<TDocument>(Guid streamId, Func<TDocument, Guid[][]> prerequisitesOf)
    where TDocument : class
{
    /// <summary>Whether every listed prerequisite exists; enough for a new entry, which nothing can require yet.</summary>
    public static async Task<bool> AllExistAsync(
        IQuerySession session,
        IReadOnlySet<Guid> entryIds,
        CancellationToken cancellationToken) =>
        entryIds.Count == 0 ||
        (await session.LoadManyAsync<TDocument>(cancellationToken, entryIds.ToArray())).Count == entryIds.Count;

    /// <summary>
    /// Loads every entry reachable from the requested prerequisites and checks that the edited entry is not among
    /// them. It also appends to the catalog's prerequisite-graph stream: concurrent prerequisite changes both append
    /// there, so the stream version check rejects the later one. Checking only the versions of the streams read is
    /// not enough, because two overlapping commits each check before the other has committed.
    /// </summary>
    public async Task<PrerequisiteGraphOutcome> LockAsync(
        IDocumentSession session,
        Guid entryId,
        Guid[][] groups,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var graph = await session.Events.FetchForWriting<PrerequisiteGraphDocument>(streamId, cancellationToken);
        graph.AppendOne(new PrerequisiteGraphChanged(entryId, now));
        var prerequisitesByEntry = new Dictionary<Guid, IReadOnlyList<IReadOnlyList<Guid>>>();
        var directPrerequisites = PrerequisiteGroups.Referenced(groups);
        var frontier = directPrerequisites.Where(id => id != entryId).ToArray();
        while (frontier.Length > 0)
        {
            var streams = await session.Events.FetchManyForWriting<TDocument>(frontier, cancellationToken);
            for (var index = 0; index < frontier.Length; index++)
            {
                var stream = streams[index];
                if (stream.Aggregate is null && directPrerequisites.Contains(frontier[index]))
                {
                    return PrerequisiteGraphOutcome.UnknownPrerequisite;
                }

                // A second guard: it rejects a prerequisite change committed before this save, even by a future
                // writer that forgets to append to the prerequisite-graph stream.
                stream.AlwaysEnforceConsistency = true;
                prerequisitesByEntry[frontier[index]] = stream.Aggregate is { } entry ? prerequisitesOf(entry) : [];
            }

            frontier = frontier
                .SelectMany(id => PrerequisiteGroups.Referenced(prerequisitesByEntry[id]))
                .Where(id => id != entryId && !prerequisitesByEntry.ContainsKey(id))
                .Distinct()
                .ToArray();
        }

        var createsLoop = PrerequisiteGroups.CreatesLoop(
            entryId,
            groups,
            id => prerequisitesByEntry.TryGetValue(id, out var prerequisites) ? prerequisites : []);
        return createsLoop ? PrerequisiteGraphOutcome.Loop : PrerequisiteGraphOutcome.Succeeded;
    }
}
