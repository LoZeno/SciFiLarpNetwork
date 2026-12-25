using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>
/// Every start, cancellation and completion is appended to the character's one stream, so of two that overlap the later
/// one runs again and sees the first.
/// </summary>
internal sealed class WorkbenchService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    ScannedCards scannedCards,
    ICharacterGameFlagService characterGameFlags,
    IGameSettingsService<WaitTimes> waitTimes,
    IGameSettingsService<FailureUsesUpInputs> failureSwitches,
    TimeProvider timeProvider) : IWorkbenchService
{
    private const int Attempts = 5;

    public async Task<bool> FailureUsesUpCardsAsync(Workbench workbench, CancellationToken cancellationToken = default) =>
        WorkbenchDefinition.Of(workbench).FailureUsesUpInputs((await failureSwitches.GetAsync(cancellationToken)).Values);

    public async Task<WorkbenchCardAnswer> ReadCardAsync(Workbench workbench, string? code, IReadOnlyList<Guid> benchCardIds,
        CancellationToken cancellationToken = default)
    {
        var card = await scannedCards.FindAsync(code, cancellationToken);
        if (!card.IsKnown)
        {
            return Refused(WorkbenchAnswerOutcome.CodeNotRecognized);
        }

        if (card.Copy is not { Kind: CopySubjectKind.Substance } copy)
        {
            return Refused(WorkbenchAnswerOutcome.WrongCardKind);
        }

        await using var query = sessions.QuerySession();
        var substance = await query.LoadAsync<SubstanceDocument>(copy.SubjectId, cancellationToken);
        return substance is not { Role: SubstanceRole.Ingredient } ? Refused(WorkbenchAnswerOutcome.WrongCardKind)
            : !copy.IsActive ? Refused(WorkbenchAnswerOutcome.CardUsedUp)
            : benchCardIds.Contains(copy.CopyId) ? Refused(WorkbenchAnswerOutcome.CardAlreadyOnBench)
            : new WorkbenchCardAnswer(WorkbenchAnswerOutcome.Succeeded, new WorkbenchCard(copy.CopyId, substance.Name));

        static WorkbenchCardAnswer Refused(WorkbenchAnswerOutcome outcome) => new(outcome, null);
    }

    public async Task<WorkbenchAttemptAnswer> StartAsync(Guid characterId, Workbench workbench, Guid requestId,
        IReadOnlyList<Guid> cardIds, bool sawFailureWarning, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return WorkbenchAttemptAnswer.Refused(WorkbenchAnswerOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(characterId, StartAction(workbench), requestId,
            new { CardIds = cardIds.Order(), sawFailureWarning });
        return await RetriedAsync(() =>
            TryStartAsync(characterId, WorkbenchDefinition.Of(workbench), request, cardIds, sawFailureWarning, cancellationToken));
    }

    public Task<WorkbenchAttemptAnswer> FinishAsync(Guid characterId, Workbench workbench, Guid attemptId,
        CancellationToken cancellationToken = default) =>
        RetriedAsync(() => TryFinishAsync(characterId, workbench, attemptId, cancellationToken));

    public Task CancelAsync(Guid characterId, Workbench workbench, Guid attemptId, CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(async () =>
        {
            await using var session = OpenSession(characterId);
            var stream = await session.Events.FetchForWriting<WorkbenchBenchDocument>(
                WorkbenchRules.StreamId(characterId), cancellationToken);
            var now = timeProvider.GetUtcNow();
            if (await FindAsync(session, characterId, workbench, attemptId, cancellationToken) is not { } attempt || !attempt.IsOpen(now))
            {
                return false;
            }

            stream.AppendOne(new WorkbenchAttemptCancelled(attemptId, characterId, now));
            await session.SaveChangesAsync(cancellationToken);
            return true;
        });

    public async Task<WorkbenchStartClosure> CloseStartAsync(Guid characterId, Workbench workbench, Guid requestId,
        CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return new WorkbenchStartClosure(WorkbenchAnswerOutcome.InvalidRequestId, null);
        }

        var first = await requests.CloseAsync(characterId, StartAction(workbench), requestId, cancellationToken);
        return new WorkbenchStartClosure(WorkbenchAnswerOutcome.Succeeded, first?.RecordId);
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<WorkbenchAttemptAnswer?> TryStartAsync(Guid characterId, WorkbenchDefinition workbench,
        ClientRequest request, IReadOnlyList<Guid> cardIds, bool sawFailureWarning, CancellationToken cancellationToken)
    {
        await using var session = OpenSession(characterId);
        if (await FindRepeatedAsync(session, characterId, workbench.Workbench, request, cancellationToken) is { } repeated)
        {
            return repeated;
        }

        var stream = await session.Events.FetchForWriting<WorkbenchBenchDocument>(
            WorkbenchRules.StreamId(characterId), cancellationToken);
        var (subjectIds, refusal) = await session.ReadMixAsync(cardIds, cancellationToken);
        var usesUp = await FailureUsesUpCardsAsync(workbench.Workbench, cancellationToken);
        if (refusal is null && usesUp && !sawFailureWarning)
        {
            refusal = WorkbenchAttemptAnswer.Refused(WorkbenchAnswerOutcome.FailureNowUsesUpCards);
        }

        var now = timeProvider.GetUtcNow();
        if (refusal is null && CharacterStartLimit.WaitBeforeStart(stream.Aggregate?.RecentStarts ?? [], now) is { } retryAfter)
        {
            refusal = WorkbenchAttemptAnswer.Refused(WorkbenchAnswerOutcome.TooManyStarts) with { RetryAfter = retryAfter };
        }

        if (refusal is not null)
        {
            // Another copy of this request may have started the attempt, and used up the cards, after its id was looked up.
            return await FindRepeatedAsync(session, characterId, workbench.Workbench, request, cancellationToken) ?? refusal;
        }

        if (stream.Aggregate is { } bench
            && await session.LoadAsync<WorkbenchAttemptDocument>(bench.LatestAttemptId, cancellationToken) is { } latest
            && latest.IsOpen(now))
        {
            stream.AppendOne(new WorkbenchAttemptCancelled(latest.Id, characterId, now));
        }

        var level = await characterGameFlags.GetLevelAsync(characterId, workbench.ImprovementFlag, cancellationToken);
        var mix = await session.MatchAsync(workbench, subjectIds, level, cancellationToken);
        var waitSeconds = workbench.WaitSeconds((await waitTimes.GetAsync(cancellationToken)).Values);
        var started = new WorkbenchAttemptStarted(Guid.NewGuid(), characterId, workbench.Workbench, [.. cardIds], mix.Match,
            mix.ProductKind, mix.ProductSubjectId, mix.RecipeLevel, level, waitSeconds, usesUp, now);
        stream.AppendOne(started);
        requests.SaveResult(session, request, new SavedClientRequest(started.AttemptId, RecordVersion: 1));
        return await TrySaveAsync(session, cancellationToken)
            ? WorkbenchAttemptAnswer.Of(new WorkbenchAttempt(started.AttemptId, now, waitSeconds, Result: null))
            : null;
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<WorkbenchAttemptAnswer?> TryFinishAsync(Guid characterId, Workbench workbench, Guid attemptId,
        CancellationToken cancellationToken)
    {
        await using var session = OpenSession(characterId);
        var stream = await session.Events.FetchForWriting<WorkbenchBenchDocument>(
            WorkbenchRules.StreamId(characterId), cancellationToken);
        if (await FindAsync(session, characterId, workbench, attemptId, cancellationToken) is not { } attempt)
        {
            return WorkbenchAttemptAnswer.Refused(WorkbenchAnswerOutcome.Stopped);
        }

        var now = timeProvider.GetUtcNow();
        if (!attempt.IsOpen(now) || now < attempt.ReadyAtUtc)
        {
            return await AnswerAsync(session, attempt, cancellationToken);
        }

        stream.AppendOne(await session.CompleteAsync(attempt, now, cancellationToken));
        if (!await TrySaveAsync(session, cancellationToken))
        {
            return null;
        }

        // The outcome is saved, so a client that gave up waiting must not make it look like a failure.
        await using var query = sessions.QuerySession();
        var completed = await query.LoadAsync<WorkbenchAttemptDocument>(attemptId, CancellationToken.None);
        return await AnswerAsync(query, completed!, CancellationToken.None);
    }

    /// <returns>The answer to a request id used before, or <see langword="null"/> when it is new.</returns>
    private async Task<WorkbenchAttemptAnswer?> FindRepeatedAsync(IQuerySession session, Guid characterId, Workbench workbench,
        ClientRequest request, CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        switch (match)
        {
            case ClientRequestMatch.New:
                return null;
            case ClientRequestMatch.Repeated
                when first is not null && await FindAsync(session, characterId, workbench, first.RecordId, cancellationToken) is { } attempt:
                // The result is asked for on its own, so a repeated start only says that the attempt is over.
                return attempt.Outcome is null ? await AnswerAsync(session, attempt, cancellationToken) : Running(attempt);
            case ClientRequestMatch.Cancelled:
                return WorkbenchAttemptAnswer.Refused(WorkbenchAnswerOutcome.RequestCancelled);
            default:
                return WorkbenchAttemptAnswer.Refused(WorkbenchAnswerOutcome.RequestIdInUse);
        }
    }

    private async Task<WorkbenchAttemptAnswer> AnswerAsync(IQuerySession session, WorkbenchAttemptDocument attempt,
        CancellationToken cancellationToken) =>
        attempt.Outcome switch
        {
            WorkbenchOutcome.CardUsedUpElsewhere => WorkbenchAttemptAnswer.UsedUp(attempt.CardIdsUsedUpElsewhere),
            { } outcome => WorkbenchAttemptAnswer.Of(new WorkbenchAttempt(attempt.Id, attempt.StartedAtUtc, 0,
                new WorkbenchResult(outcome, attempt.ProductId is { } productId
                    ? await DescribeProductAsync(session, productId, cancellationToken)
                    : null))),
            null => attempt.IsOpen(timeProvider.GetUtcNow())
                ? Running(attempt)
                : WorkbenchAttemptAnswer.Refused(WorkbenchAnswerOutcome.Stopped)
        };

    private WorkbenchAttemptAnswer Running(WorkbenchAttemptDocument attempt)
    {
        var left = attempt.ReadyAtUtc - timeProvider.GetUtcNow();
        return WorkbenchAttemptAnswer.Of(new WorkbenchAttempt(
            attempt.Id, attempt.StartedAtUtc, Math.Max(0, (int)Math.Ceiling(left.TotalSeconds)), Result: null));
    }

    private static async Task<MadeProduct> DescribeProductAsync(IQuerySession session, Guid productId,
        CancellationToken cancellationToken)
    {
        var product = await session.LoadAsync<WorkbenchProductDocument>(productId, cancellationToken)
                      ?? throw new InvalidOperationException($"The product {productId} is missing.");
        var substance = await session.LoadAsync<SubstanceDocument>(product.SubjectId, cancellationToken)
                        ?? throw new InvalidOperationException(
                            $"Product {productId} names the missing substance {product.SubjectId}.");
        return new MadeProduct(product.PickupCode,
            await session.DescribeForPlayersAsync(substance, isUsedUp: false, cancellationToken));
    }

    /// <returns><see langword="null"/> when the character has no such attempt at the workbench.</returns>
    private static async Task<WorkbenchAttemptDocument?> FindAsync(IQuerySession session, Guid characterId, Workbench workbench,
        Guid attemptId, CancellationToken cancellationToken) =>
        await session.LoadAsync<WorkbenchAttemptDocument>(attemptId, cancellationToken) is { } attempt
        && attempt.CharacterId == characterId && attempt.Workbench == workbench
            ? attempt
            : null;

    private IDocumentSession OpenSession(Guid characterId) => sessions.OpenSession(characterId.ToString("D"));

    private static async Task<WorkbenchAttemptAnswer> RetriedAsync(Func<Task<WorkbenchAttemptAnswer?>> attempt)
    {
        for (var tried = 0; tried < Attempts; tried++)
        {
            if (await attempt() is { } answer)
            {
                return answer;
            }
        }

        return WorkbenchAttemptAnswer.Refused(WorkbenchAnswerOutcome.ConcurrentChange);
    }

    /// <returns>
    /// <see langword="false"/> when another change of the character or of a card, another copy of this request, or a
    /// product with the same pickup code was saved first.
    /// </returns>
    private static async Task<bool> TrySaveAsync(IDocumentSession session, CancellationToken cancellationToken)
    {
        try
        {
            return await session.TrySaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is ExistingStreamIdCollisionException or DocumentAlreadyExistsException)
        {
            return false;
        }
    }

    private static string StartAction(Workbench workbench) => $"workbench/{workbench}/start";
}
