using JasperFx;
using Marten;
using Microsoft.Extensions.Logging;
using JasperFx.Events;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Domain.Events.AccessCodeEvents;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards;

/// <summary>
/// Each character's code at an event is its own stream, whose id comes from both identifiers. A print fetches every
/// stream for writing before Typst runs and saves only after the PDF is made, so of two prints racing for one character
/// only the first commits, and a failed render leaves the printed cards working.
/// </summary>
internal sealed partial class AccessCardPrintService(
    AttributedSessionFactory sessions,
    IAccessCardRenderer renderer,
    ICardTemplateService<AccessCardDocument> templates,
    TimeProvider timeProvider,
    ILogger<AccessCardPrintService> logger) : IAccessCardPrintService
{
    private static readonly string SampleCodeHash =
        SecretTokens.HashSecret(AccessCodeText.Text.Normalize(IAccessCardPrintService.SampleCode)!);

    public async Task<AccessCardPrintResult> PrintAsync(
        AccessCardPrintRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (failure, cards) = await LoadCardsAsync(session, request, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        var streams = new List<IEventStream<AccessCodeDocument>>(cards.Count);
        var hashes = new HashSet<string>(StringComparer.Ordinal) { SampleCodeHash };
        var printed = new List<AccessCard>(cards.Count);
        foreach (var (characterId, card) in cards)
        {
            var streamId = AccessCodeStreams.StreamId(request.EventId, characterId);
            streams.Add(await session.Events.FetchForWriting<AccessCodeDocument>(streamId, cancellationToken));
            var code = await CreateUnusedCodeAsync(session, hashes, cancellationToken);
            session.Store(new AccessCodeSecretDocument(streamId, SecretTokens.HashSecret(code)));
            printed.Add(card with { AccessCode = GroupedCodeText.Format(code) });
        }

        var pdf = await RenderAsync(request, printed, cancellationToken);
        var now = timeProvider.GetUtcNow();
        foreach (var (stream, (characterId, _)) in streams.Zip(cards))
        {
            stream.AppendOne(new AccessCodeIssued(request.EventId, characterId, now));
        }

        return await SaveAsync(session, request.EventId, cancellationToken) is { } outcome
            ? AccessCardPrintResult.Failure(outcome)
            : AccessCardPrintResult.Success(pdf);
    }

    public async Task<AccessCardPrintResult> PreviewAsync(
        AccessCardPrintRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var (failure, cards) = await LoadCardsAsync(query, request, cancellationToken);
        return failure ?? AccessCardPrintResult.Success(
            await RenderAsync(request, [.. cards.Select(entry => entry.Card)], cancellationToken));
    }

    /// <returns>A refusal, or the cards in print order with the sample code, each with its character.</returns>
    private static async Task<(AccessCardPrintResult? Failure, IReadOnlyList<(Guid CharacterId, AccessCard Card)> Cards)>
        LoadCardsAsync(IQuerySession session, AccessCardPrintRequest request, CancellationToken cancellationToken)
    {
        var characterIds = request.CharacterIds.Distinct().ToArray();
        if (characterIds.Length == 0)
        {
            return (AccessCardPrintResult.Failure(AccessCardOutcome.NoCharactersSelected), []);
        }

        if (characterIds.Length > IAccessCardPrintService.MaxCards)
        {
            return (AccessCardPrintResult.Failure(AccessCardOutcome.TooManyCharacters), []);
        }

        if (await session.LoadAsync<LarpEventDocument>(request.EventId, cancellationToken) is not { } larpEvent)
        {
            return (AccessCardPrintResult.Failure(AccessCardOutcome.EventNotFound), []);
        }

        var characters = (await session.LoadManyAsync<CharacterDocument>(cancellationToken, characterIds))
            .ToDictionary(character => character.Id);
        var unknown = characterIds.Where(id => !characters.ContainsKey(id)).ToArray();
        if (unknown.Length > 0)
        {
            return (new AccessCardPrintResult(AccessCardOutcome.UnknownCharacters, null, unknown), []);
        }

        var participants = larpEvent.Participants.ToDictionary(participant => participant.CharacterId);
        if (characterIds.Any(id => !participants.ContainsKey(id)))
        {
            return (AccessCardPrintResult.Failure(AccessCardOutcome.NotRegistered), []);
        }

        return (null,
        [
            .. characterIds.Select(id => (id, Card(characters[id], larpEvent, participants[id])))
        ]);
    }

    private static AccessCard Card(CharacterDocument character, LarpEventDocument larpEvent, LarpEventParticipant participant)
    {
        var dates = larpEvent.Days
            .Where(day => participant.DayIds.Contains(day.DayId))
            .Select(day => day.Date)
            .Order()
            .ToArray();
        return new AccessCard(character.Number, character.Title, character.Name, larpEvent.Name,
            new CardValidity(dates[0], dates[^1]), IAccessCardPrintService.SampleCode);
    }

    private async Task<byte[]> RenderAsync(
        AccessCardPrintRequest request,
        IReadOnlyList<AccessCard> cards,
        CancellationToken cancellationToken) =>
        await renderer.RenderAsync(
            new AccessCardDocument(request.Language, request.Labels, cards),
            await templates.GetSourceAsync(cancellationToken),
            cancellationToken);

    /// <summary>
    /// Codes are drawn from about 790 million billion values, so a clash with a stored hash, another code of this print,
    /// or the sample code is unlikely but checked; the unique index on the hash still refuses a clash committed at the
    /// same moment.
    /// </summary>
    private static async Task<string> CreateUnusedCodeAsync(
        IQuerySession session,
        HashSet<string> hashes,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = AccessCodeText.Text.Create();
            var hash = SecretTokens.HashSecret(code);
            if (!hashes.Contains(hash) &&
                !await session.Query<AccessCodeSecretDocument>().AnyAsync(secret => secret.CodeHash == hash, cancellationToken))
            {
                hashes.Add(hash);
                return code;
            }
        }
    }

    /// <returns>Why nothing was saved, or <see langword="null"/> when the codes were saved.</returns>
    /// <remarks>
    /// A stream that has no event yet is started by its first print; two first prints both fetch it at version 0, and
    /// the later commit is rejected when it starts the stream again. A database failure is logged with its SQL state
    /// but no command parameters, so no code hash reaches the log.
    /// </remarks>
    private async Task<AccessCardOutcome?> SaveAsync(IDocumentSession session, Guid eventId,
        CancellationToken cancellationToken)
    {
        try
        {
            await session.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (Exception exception) when (exception is ConcurrencyException or Marten.Exceptions.ExistingStreamIdCollisionException)
        {
            return AccessCardOutcome.ConcurrentChange;
        }
        catch (Exception exception) when (exception is NpgsqlException or Marten.Exceptions.MartenCommandException)
        {
            var sqlState = (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState;
            LogNotSaved(exception, eventId, exception.GetType().Name, sqlState ?? "none");
            return AccessCardOutcome.NotSaved;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Access cards for event {EventId} were not saved: {Failure} (SQL state {SqlState}).")]
    private partial void LogNotSaved(Exception exception, Guid eventId, string failure, string sqlState);
}
