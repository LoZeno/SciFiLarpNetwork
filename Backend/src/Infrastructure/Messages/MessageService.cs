using Marten;
using Marten.Exceptions;
using Marten.Pagination;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>
/// A message is its own stream, started with the identifier the client chose, so a repeated submission collides with
/// the message already sent instead of sending it twice. The sender and recipients are only read: a character
/// archived at the moment of sending still gets the message, as it would had it been archived a moment later. A send
/// that places media tells the media through <see cref="MediaReferences"/>.
/// </summary>
internal sealed partial class MessageService(
    AttributedSessionFactory sessions,
    MediaReferences mediaReferences,
    TimeProvider timeProvider,
    ILogger<MessageService> logger)
    : IMessageService
{
    /// <summary>
    /// Each lost commit means another change was saved. Only one of several sends placing the same media item at the
    /// same moment commits each round, so a send can lose once for every other such send; five tries cover the few
    /// administrators of an event. Beyond that the send fails with an error instead of looping without end.
    /// </summary>
    private const int MaximumSendAttempts = 5;

    private static readonly ContentBodyOutcomes<MessageOutcome> BodyOutcomes = new(
        ExternalImage: MessageOutcome.ExternalImage,
        MissingMediaText: MessageOutcome.MissingMediaText,
        InvalidMediaReference: MessageOutcome.InvalidMediaReference,
        TooManyMedia: MessageOutcome.TooManyMedia,
        UnknownMedia: MessageOutcome.UnknownMedia,
        OptionsOnPicture: MessageOutcome.OptionsOnPicture);

    public async Task<MessagePage> GetMessagesAsync(MessageQuery query, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        IQueryable<MessageDocument> messages = session.Query<MessageDocument>();
        if (query.CharacterId is { } characterId)
        {
            messages = messages.Where(message => message.RecipientIds.Contains(characterId));
        }

        var page = await messages
            .OrderByDescending(message => message.SentAtUtc)
            .ThenByDescending(message => message.Id)
            .ToPagedListAsync(query.PageNumber, MessageQuery.PageSize, cancellationToken);
        var characters = await CharactersAsync(session, page.Select(message => message.SenderId), cancellationToken);
        return new MessagePage(
            page.Select(message => new MessageSummary(
                    message.Id,
                    characters.Describe(message.SenderId),
                    message.RecipientIds.Length,
                    message.Title,
                    message.SentAtUtc,
                    message.ReplyToMessageId))
                .ToArray(),
            (int)page.PageNumber,
            Math.Max(1, (int)page.PageCount),
            page.TotalItemCount);
    }

    public async Task<MessageResult<MessageDetails>> OpenMessageAsync(Guid messageId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<MessageDocument>(messageId, cancellationToken) is not { } message)
        {
            return Failure(MessageOutcome.NotFound);
        }

        // The opening is history of its own: nothing decides on it, so it is appended without a version check.
        session.Events.Append(messageId, new MessageOpened(messageId, timeProvider.GetUtcNow()));
        await session.SaveChangesAsync(cancellationToken);
        return Success(await ToDetailsAsync(session, message, cancellationToken));
    }

    public async Task<MessageResult<MessageDetails>> SendMessageAsync(MessageDraft draft,
        CancellationToken cancellationToken = default)
    {
        if (MessageDraftValidator.Validate(draft) is { } invalid)
        {
            return Failure(invalid);
        }

        var body = ContentBodyMedia.Check(draft.Body!, MessageTexts.MaximumMediaPerMessage);
        if (BodyOutcomes.Map(body.Problem) is { } refused)
        {
            return Failure(refused);
        }

        for (var attempt = 1; attempt <= MaximumSendAttempts; attempt++)
        {
            if (await TrySendAsync(draft, body, cancellationToken) is { } answer)
            {
                return answer;
            }

            LogLostCommit(draft.MessageId, attempt);
        }

        LogGaveUp(draft.MessageId, MaximumSendAttempts);
        throw new InvalidOperationException(
            $"Sending message {draft.MessageId:D} lost its commit {MaximumSendAttempts} times in a row.");
    }

    /// <summary>
    /// Sends the message on the data as it is now. When the commit loses to a change of a placed media item (its removal,
    /// or another message placing it), or to a copy of the same submission that placed it first, nothing was written and
    /// <see langword="null"/> asks for another try, which then sees that change.
    /// </summary>
    private async Task<MessageResult<MessageDetails>?> TrySendAsync(
        MessageDraft draft,
        ContentBodyCheck body,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<MessageDocument>(draft.MessageId, cancellationToken) is { } existing)
        {
            return await RepeatedAsync(session, existing, draft, cancellationToken);
        }

        if (await CheckAsync(session, draft, cancellationToken) is { Outcome: not MessageOutcome.Succeeded } rejected)
        {
            return rejected;
        }

        if (BodyOutcomes.Map(await mediaReferences.PlaceAsync(session, MediaOrigin.Messages, draft.MessageId,
                body.Embeds, [], cancellationToken)) is { } refused)
        {
            return Failure(refused);
        }

        session.Events.StartStream<MessageDocument>(draft.MessageId, new MessageSent(
            draft.MessageId,
            draft.SenderId,
            draft.DistinctRecipientIds,
            draft.Title!.Trim(),
            draft.Body!,
            draft.ReplyToMessageId,
            body.MediaIds,
            timeProvider.GetUtcNow()));
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return null;
            }
        }
        catch (ExistingStreamIdCollisionException)
        {
            // The same submission committed first, or the identifier names another stream.
            await using var query = sessions.QuerySession();
            return await query.LoadAsync<MessageDocument>(draft.MessageId, cancellationToken) is { } committed
                ? await RepeatedAsync(query, committed, draft, cancellationToken)
                : Failure(MessageOutcome.MessageIdInUse);
        }

        var saved = await session.LoadAsync<MessageDocument>(draft.MessageId, cancellationToken);
        return Success(await ToDetailsAsync(session, saved!, cancellationToken));
    }

    /// <summary>
    /// Checks the stored data a new message refers to. A repeated submission skips this, so it still returns the
    /// message when a character was archived after the first one was sent.
    /// </summary>
    private static async Task<MessageResult<MessageDetails>> CheckAsync(
        IQuerySession session,
        MessageDraft draft,
        CancellationToken cancellationToken)
    {
        if (draft.ReplyToMessageId is { } source &&
            await session.LoadAsync<MessageDocument>(source, cancellationToken) is null)
        {
            return Failure(MessageOutcome.UnknownReplySource);
        }

        Guid[] characterIds = [.. new[] { draft.SenderId }.Concat(draft.DistinctRecipientIds).Distinct()];
        var characters = (await session.LoadManyAsync<CharacterDocument>(cancellationToken, characterIds))
            .ToDictionary(character => character.Id);
        Guid[] unknown = [.. characterIds.Where(id => !characters.ContainsKey(id))];
        if (unknown.Length > 0)
        {
            return Failure(MessageOutcome.UnknownCharacters, unknown);
        }

        Guid[] archived = [.. characterIds.Where(id => characters[id].IsArchived)];
        return archived.Length > 0
            ? Failure(MessageOutcome.ArchivedCharacters, archived)
            : new MessageResult<MessageDetails>(MessageOutcome.Succeeded, null, []);
    }

    private static async Task<MessageResult<MessageDetails>> RepeatedAsync(
        IQuerySession session,
        MessageDocument existing,
        MessageDraft draft,
        CancellationToken cancellationToken) =>
        existing.SenderId == draft.SenderId &&
        existing.RecipientIds.SequenceEqual(draft.DistinctRecipientIds) &&
        existing.Title == draft.Title!.Trim() &&
        existing.Body == draft.Body &&
        existing.ReplyToMessageId == draft.ReplyToMessageId
            ? Success(await ToDetailsAsync(session, existing, cancellationToken))
            : Failure(MessageOutcome.MessageIdInUse);

    private static async Task<MessageDetails> ToDetailsAsync(
        IQuerySession session,
        MessageDocument message,
        CancellationToken cancellationToken)
    {
        var characters = await CharactersAsync(session, [message.SenderId, .. message.RecipientIds], cancellationToken);
        var source = message.ReplyToMessageId is { } sourceId
            ? await session.LoadAsync<MessageDocument>(sourceId, cancellationToken)
            : null;
        var media = message.MediaIds.Length == 0
            ? []
            : (await session.LoadManyAsync<MediaDocument>(cancellationToken, message.MediaIds)).ToDictionary(item => item.Id);
        var administrators = await AdministratorNames.LoadAsync(
            session, [message.SentBy, .. media.Values.Select(item => item.UploadedBy)], cancellationToken);
        return new MessageDetails(
            message.Id,
            characters.Describe(message.SenderId),
            message.RecipientIds.Select(characters.Describe).ToArray(),
            message.Title,
            message.Body,
            message.SentAtUtc,
            administrators.Describe(message.SentBy),
            source is null ? null : new MessageReference(source.Id, source.Title),
            [.. message.MediaIds.Where(media.ContainsKey).Select(id => media[id].ToSummary(administrators))]);
    }

    private static async Task<MessageCharacters> CharactersAsync(
        IQuerySession session,
        IEnumerable<Guid> characterIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. characterIds.Distinct()];
        if (ids.Length == 0)
        {
            return new MessageCharacters(new Dictionary<Guid, CharacterDocument>());
        }

        return new MessageCharacters((await session.LoadManyAsync<CharacterDocument>(cancellationToken, ids))
            .ToDictionary(character => character.Id));
    }

    private static MessageResult<MessageDetails> Success(MessageDetails details) =>
        new(MessageOutcome.Succeeded, details, []);

    private static MessageResult<MessageDetails> Failure(MessageOutcome outcome, IReadOnlyList<Guid>? characterIds = null) =>
        new(outcome, null, characterIds ?? []);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending message {MessageId} lost its commit on attempt {Attempt}; trying again.")]
    private partial void LogLostCommit(Guid messageId, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending message {MessageId} lost its commit {Attempts} times in a row; giving up.")]
    private partial void LogGaveUp(Guid messageId, int attempts);

    private sealed record MessageCharacters(IReadOnlyDictionary<Guid, CharacterDocument> Characters)
    {
        public MessageCharacter Describe(Guid characterId) =>
            Characters.TryGetValue(characterId, out var character)
                ? new MessageCharacter(characterId, true, character.Number, character.Name, character.IsArchived)
                : new MessageCharacter(characterId, false, null, null, false);
    }
}
