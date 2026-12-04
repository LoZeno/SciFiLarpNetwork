using Marten;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Conditions;

/// <summary>
/// Saving follows Marten's command handler workflow: <c>FetchForWriting</c> on the character stream at the edited
/// version, then one <c>SaveChangesAsync</c>. The condition stream is only read: a condition archived at the same
/// moment leaves an assignment made before the archive, which the specification keeps, so it is not locked.
/// </summary>
internal sealed class CharacterConditionService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : ICharacterConditionService
{
    public async Task<CharacterConditionsSummary?> GetCharacterConditionsAsync(Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<CharacterDocument>(characterId, cancellationToken) is { } character
            ? await ToSummaryAsync(query, character, cancellationToken)
            : null;
    }

    public async Task<ConditionResult<CharacterConditionsSummary>> AssignConditionAsync(
        Guid characterId,
        long expectedVersion,
        Guid conditionId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (fetch, stream) = await session.FetchForEditAsync<CharacterDocument>(characterId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } character)
        {
            return Failure(ToOutcome(fetch));
        }

        if (await session.LoadAsync<ConditionDocument>(conditionId, cancellationToken) is not { } condition)
        {
            return Failure(ConditionOutcome.UnknownCondition);
        }

        if (Has(character, conditionId))
        {
            return Failure(ConditionOutcome.ConditionAlreadyAssigned);
        }

        if (condition.IsArchived)
        {
            return Failure(ConditionOutcome.ConditionArchived);
        }

        stream.AppendOne(new CharacterConditionAssigned(characterId, conditionId, timeProvider.GetUtcNow()));
        return await SaveAsync(session, characterId, cancellationToken);
    }

    public async Task<ConditionResult<CharacterConditionsSummary>> RemoveConditionAsync(
        Guid characterId,
        long expectedVersion,
        Guid conditionId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (fetch, stream) = await session.FetchForEditAsync<CharacterDocument>(characterId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } character)
        {
            return Failure(ToOutcome(fetch));
        }

        if (!Has(character, conditionId))
        {
            return Failure(ConditionOutcome.ConditionNotAssigned);
        }

        stream.AppendOne(new CharacterConditionRemoved(characterId, conditionId, timeProvider.GetUtcNow()));
        return await SaveAsync(session, characterId, cancellationToken);
    }

    private static bool Has(CharacterDocument character, Guid conditionId) =>
        character.Conditions.Any(assignment => assignment.ConditionId == conditionId);

    private static ConditionOutcome ToOutcome(EditFetch fetch) =>
        fetch == EditFetch.StaleVersion ? ConditionOutcome.StaleVersion : ConditionOutcome.NotFound;

    private static ConditionResult<CharacterConditionsSummary> Failure(ConditionOutcome outcome) =>
        ConditionResult<CharacterConditionsSummary>.Failure(outcome);

    private static async Task<ConditionResult<CharacterConditionsSummary>> SaveAsync(
        IDocumentSession session,
        Guid characterId,
        CancellationToken cancellationToken)
    {
        // Only the character stream is appended to, so a rejected commit means the character itself moved on.
        if (!await session.TrySaveChangesAsync(cancellationToken))
        {
            return Failure(ConditionOutcome.StaleVersion);
        }

        // Once committed, a cancelled read-back must not look like a failed command.
        var saved = await session.LoadAsync<CharacterDocument>(characterId, CancellationToken.None);
        return ConditionResult<CharacterConditionsSummary>.Success(
            await ToSummaryAsync(session, saved!, CancellationToken.None));
    }

    private static async Task<CharacterConditionsSummary> ToSummaryAsync(
        IQuerySession session,
        CharacterDocument character,
        CancellationToken cancellationToken)
    {
        var conditionIds = character.Conditions.Select(assignment => assignment.ConditionId).ToArray();
        var conditions = conditionIds.Length == 0
            ? []
            : (await session.LoadManyAsync<ConditionDocument>(cancellationToken, conditionIds)).ToDictionary(condition => condition.Id);
        return new CharacterConditionsSummary(
            character.Id,
            character.Number,
            character.Name,
            character.Conditions
                .Select(assignment => (Assignment: assignment, Condition: conditions[assignment.ConditionId]))
                .OrderBy(owned => owned.Condition.NormalizedName, StringComparer.Ordinal)
                .Select(owned => new CharacterConditionSummary(
                    owned.Condition.Id,
                    owned.Condition.Name,
                    owned.Condition.Description,
                    owned.Condition.IsArchived,
                    owned.Assignment.AssignedAtUtc))
                .ToArray(),
            character.Version);
    }
}
