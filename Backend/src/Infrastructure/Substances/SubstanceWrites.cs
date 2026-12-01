using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>Commits substance commands and decides what a rejected commit means.</summary>
internal static class SubstanceWrites
{
    extension(IDocumentSession session)
    {
        /// <summary>
        /// Commits the command and returns the saved substance. A commit rejected by a version check is
        /// <see cref="SubstanceOutcome.StaleVersion"/> only when the substance itself moved on from
        /// <paramref name="editedVersion"/>; otherwise another command changed shared data first, which is
        /// <see cref="SubstanceOutcome.ConcurrentChange"/>. When a unique index rejects the commit, a concurrent command
        /// claimed the same name or recipe first.
        /// </summary>
        public async Task<SubstanceResult<SubstanceSummary>> SaveSubstanceAsync(
            AttributedSessionFactory sessions,
            Guid substanceId,
            long? editedVersion,
            string normalizedName,
            CancellationToken cancellationToken)
        {
            var outcome = await session.CommitSubstanceAsync(sessions, substanceId, editedVersion, normalizedName, cancellationToken);
            return outcome == SubstanceOutcome.Succeeded
                ? SubstanceResult<SubstanceSummary>.Success(await session.ReadBackSubstanceAsync(substanceId))
                : SubstanceResult<SubstanceSummary>.Failure(outcome);
        }

        /// <summary>
        /// Commits the command; <see cref="SubstanceOutcome.Succeeded"/> means it committed. See
        /// <see cref="SaveSubstanceAsync"/> for what a rejected commit means.
        /// </summary>
        public async Task<SubstanceOutcome> CommitSubstanceAsync(
            AttributedSessionFactory sessions,
            Guid substanceId,
            long? editedVersion,
            string normalizedName,
            CancellationToken cancellationToken)
        {
            try
            {
                return await session.TrySaveChangesAsync(cancellationToken)
                    ? SubstanceOutcome.Succeeded
                    : await LostRaceOutcomeAsync(sessions, substanceId, editedVersion, cancellationToken);
            }
            catch (DocumentAlreadyExistsException)
            {
                return await NameOrRecipeConflictAsync(sessions, substanceId, normalizedName);
            }
        }

        /// <summary>The committed substance. Once committed, a cancelled read-back must not look like a failed command.</summary>
        public async Task<SubstanceSummary> ReadBackSubstanceAsync(Guid substanceId)
        {
            var saved = await session.LoadAsync<SubstanceDocument>(substanceId, CancellationToken.None);
            return await session.SummarizeAsync(saved!, CancellationToken.None);
        }
    }

    /// <summary>After a unique index rejected a commit: the name, when another substance now has it; otherwise the recipe.</summary>
    private static async Task<SubstanceOutcome> NameOrRecipeConflictAsync(
        AttributedSessionFactory sessions, Guid substanceId, string normalizedName)
    {
        await using var query = sessions.QuerySession();
        return await query.Query<SubstanceDocument>()
            .AnyAsync(substance => substance.NormalizedName == normalizedName && substance.Id != substanceId)
            ? SubstanceOutcome.NameAlreadyUsed
            : SubstanceOutcome.DuplicateRecipe;
    }

    private static async Task<SubstanceOutcome> LostRaceOutcomeAsync(
        AttributedSessionFactory sessions, Guid substanceId, long? editedVersion, CancellationToken cancellationToken)
    {
        if (editedVersion is not { } version)
        {
            return SubstanceOutcome.ConcurrentChange;
        }

        await using var query = sessions.QuerySession();
        return await query.LoadAsync<SubstanceDocument>(substanceId, cancellationToken) is { } current && current.Version == version
            ? SubstanceOutcome.ConcurrentChange
            : SubstanceOutcome.StaleVersion;
    }
}
