using Marten;
using SciFiLarpNetwork.Backend.Application.CardIdentifications;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.CardIdentifications;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.CardIdentificationEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications.CardIdentificationDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications;

/// <summary>
/// Every start is appended to the character's one stream, so of two overlapping starts the later one runs again, sees the
/// first and replaces it.
/// </summary>
internal sealed class CardIdentificationService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    ScannedCards scannedCards,
    IEnumerable<IIdentifiableCards> identifiableCards,
    IGameSettingsService<WaitTimes> waitTimes,
    TimeProvider timeProvider) : ICardIdentificationService
{
    private const int Attempts = 5;

    public async Task<CardIdentificationAnswer> StartAsync(IdentifyingCharacter character, CopySubjectKind cardKind,
        Guid requestId, string? code, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return Refused(CardIdentificationOutcome.InvalidRequestId);
        }

        var cards = identifiableCards.Single(cards => cards.Kind == cardKind);
        var request = ClientRequest.Create(character.CharacterId, $"card-identification/{cardKind}/start", requestId,
            CopyQrCodes.Normalize(code) ?? code);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await TryStartAsync(character, cards, request, code, cancellationToken) is { } answer)
            {
                return answer;
            }
        }

        return Refused(CardIdentificationOutcome.ConcurrentChange);
    }

    public async Task<CardIdentificationAnswer> GetAsync(IdentifyingCharacter character, CopySubjectKind cardKind,
        Guid identificationId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await ReadAsync(query, character, cardKind, identificationId, cancellationToken);
    }

    public Task StopAsync(IdentifyingCharacter character, CopySubjectKind cardKind, Guid identificationId,
        CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(async () =>
        {
            await using var session = OpenSession(character);
            var stream = await session.Events.FetchForWriting<CardIdentificationDocument>(
                CardIdentificationRules.StreamId(character.CharacterId), cancellationToken);
            var now = timeProvider.GetUtcNow();
            if (stream.Aggregate is not { } latest || !IsOpenTo(latest, character, cardKind, identificationId)
                                                   || latest.ReadyAtUtc <= now)
            {
                return false;
            }

            stream.AppendOne(new CardIdentificationStopped(identificationId, character.CharacterId, now));
            await session.SaveChangesAsync(cancellationToken);
            return true;
        });

    /// <returns><see langword="null"/> when another start was saved first and nothing was written.</returns>
    private async Task<CardIdentificationAnswer?> TryStartAsync(IdentifyingCharacter character, IIdentifiableCards cards,
        ClientRequest request, string? code, CancellationToken cancellationToken)
    {
        await using var session = OpenSession(character);
        if (await FindRepeatedAsync(session, character, cards.Kind, request, cancellationToken) is { } repeated)
        {
            return repeated;
        }

        var scanned = await scannedCards.FindAsync(code, cancellationToken);
        if (scanned.Copy is not { } copy || copy.Kind != cards.Kind)
        {
            return Refused(scanned.IsKnown
                ? CardIdentificationOutcome.WrongCardKind
                : CardIdentificationOutcome.CodeNotRecognized);
        }

        var stream = await session.Events.FetchForWriting<CardIdentificationDocument>(
            CardIdentificationRules.StreamId(character.CharacterId), cancellationToken);
        var wait = cards.WaitSeconds((await waitTimes.GetAsync(cancellationToken)).Values);
        var card = await cards.ReadAsync(session, copy, character.CharacterId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (CharacterStartLimit.WaitBeforeStart(
                stream.Aggregate?.RecentStarts ?? [], now, CardIdentificationRules.MaximumStarts) is { } retryAfter)
        {
            // The latest start may be another copy of this request, saved after its id was looked up.
            return await FindRepeatedAsync(session, character, cards.Kind, request, cancellationToken)
                   ?? Refused(CardIdentificationOutcome.TooManyStarts) with { RetryAfter = retryAfter };
        }

        var started = new CardIdentificationStarted(Guid.NewGuid(), character.CharacterId, character.CharacterSessionId,
            cards.Kind, copy.CopyId, card, wait, now);
        stream.AppendOne(started);
        requests.SaveResult(session, request, new SavedClientRequest(started.IdentificationId, RecordVersion: 1));
        return await session.TrySaveFirstAsync(cancellationToken)
            ? await GetAsync(character, cards.Kind, started.IdentificationId, CancellationToken.None)
            : null;
    }

    /// <returns>The answer to a request id used before, or <see langword="null"/> when it is new.</returns>
    private async Task<CardIdentificationAnswer?> FindRepeatedAsync(IQuerySession session, IdentifyingCharacter character,
        CopySubjectKind cardKind, ClientRequest request, CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Repeated when first is not null =>
                await ReadAsync(session, character, cardKind, first.RecordId, cancellationToken),
            _ => Refused(CardIdentificationOutcome.RequestIdInUse)
        };
    }

    private async Task<CardIdentificationAnswer> ReadAsync(IQuerySession session, IdentifyingCharacter character,
        CopySubjectKind cardKind, Guid identificationId, CancellationToken cancellationToken)
    {
        var latest = await session.LoadAsync<CardIdentificationDocument>(
            CardIdentificationRules.StreamId(character.CharacterId), cancellationToken);
        if (latest is null || !IsOpenTo(latest, character, cardKind, identificationId))
        {
            return Refused(CardIdentificationOutcome.Stopped);
        }

        var left = latest.ReadyAtUtc - timeProvider.GetUtcNow();
        return left > TimeSpan.Zero ? Told((int)Math.Ceiling(left.TotalSeconds), card: null)
            : latest.Card is { } card ? Told(0, card)
            : Refused(CardIdentificationOutcome.NotIdentifiable);

        CardIdentificationAnswer Told(int secondsLeft, IdentifiedCard? card) =>
            new(CardIdentificationOutcome.Succeeded,
                new CardIdentification(identificationId, latest.StartedAtUtc, secondsLeft, card));
    }

    private static bool IsOpenTo(CardIdentificationDocument latest, IdentifyingCharacter character,
        CopySubjectKind cardKind, Guid identificationId) =>
        latest.IdentificationId == identificationId
        && latest.CardKind == cardKind
        && latest.CharacterSessionId == character.CharacterSessionId
        && !latest.IsStopped;

    private IDocumentSession OpenSession(IdentifyingCharacter character) =>
        sessions.OpenSession(character.CharacterId.ToString("D"));

    private static CardIdentificationAnswer Refused(CardIdentificationOutcome outcome) => new(outcome, null);
}
