using JasperFx;
using JasperFx.Events;
using Marten;
using Marten.Exceptions;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Domain.Events.CardTemplateEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration.AdministratorDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.CardTemplates.CardTemplateDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardTemplates;

/// <summary>
/// Template changes follow Marten's command handler workflow on one stream per card kind:
/// <c>FetchForWriting</c> with the client's expected version, then one commit holding the content document and
/// the event. An upload is checked by printing the sample before the session is opened, so a slow check holds no
/// database resources. Each kind has its own stream, so a change to one kind never touches another.
/// </summary>
internal sealed class CardTemplateStore(AttributedSessionFactory sessions, TimeProvider timeProvider)
{
    public async Task<CardTemplateSummary> GetTemplateAsync(CardTemplateKind kind, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await SummarizeAsync(query, await query.LoadAsync<CardTemplateDocument>(kind.StreamId, cancellationToken),
            cancellationToken);
    }

    public async Task<byte[]> GetSourceAsync(CardTemplateKind kind, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<CardTemplateDocument>(kind.StreamId, cancellationToken) is { ContentId: { } contentId } &&
            await query.LoadAsync<CardTemplateContentDocument>(contentId, cancellationToken) is { } content)
        {
            return content.Content;
        }

        return await kind.LoadDefaultAsync(cancellationToken);
    }

    /// <param name="renderSample">Prints the kind's sample cards with a template source.</param>
    public async Task<CardTemplateResult> UploadAsync(
        CardTemplateKind kind,
        long expectedVersion,
        byte[] templateSource,
        Func<byte[], CancellationToken, Task<byte[]>> renderSample,
        CancellationToken cancellationToken)
    {
        if (await CurrentVersionAsync(kind, cancellationToken) != expectedVersion)
        {
            return CardTemplateResult.Failure(CardTemplateOutcome.StaleVersion);
        }

        var check = await PreviewAsync(templateSource, renderSample, cancellationToken);
        if (check.Outcome != CardTemplateOutcome.Succeeded)
        {
            return new CardTemplateResult(check.Outcome, null, check.TemplateError);
        }

        await using var session = sessions.OpenSession();
        if (await FetchExpectedAsync(session, kind, expectedVersion, cancellationToken) is not { } stream)
        {
            return CardTemplateResult.Failure(CardTemplateOutcome.StaleVersion);
        }

        var contentId = Guid.NewGuid();
        session.Store(new CardTemplateContentDocument(contentId, kind.Name, templateSource));
        stream.AppendOne(new CardTemplateUploaded(kind.Name, contentId, templateSource.Length, timeProvider.GetUtcNow()));
        return await SaveAsync(session, kind, cancellationToken);
    }

    public async Task<CardTemplateResult> ResetAsync(CardTemplateKind kind, long expectedVersion, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        if (await FetchExpectedAsync(session, kind, expectedVersion, cancellationToken) is not { } stream)
        {
            return CardTemplateResult.Failure(CardTemplateOutcome.StaleVersion);
        }

        if (stream.Aggregate?.ContentId is null)
        {
            return CardTemplateResult.Success(await SummarizeAsync(session, stream.Aggregate, cancellationToken));
        }

        stream.AppendOne(new CardTemplateReset(kind.Name, timeProvider.GetUtcNow()));
        return await SaveAsync(session, kind, cancellationToken);
    }

    /// <param name="renderSample">Prints the kind's sample cards with a template source.</param>
    public static async Task<CardTemplatePreview> PreviewAsync(
        byte[] templateSource,
        Func<byte[], CancellationToken, Task<byte[]>> renderSample,
        CancellationToken cancellationToken)
    {
        if (templateSource.Length > CardTemplateRules.MaximumByteCount)
        {
            return new CardTemplatePreview(CardTemplateOutcome.TemplateTooLarge, null, null);
        }

        // Typst compiles an empty file to blank pages, so it would pass the check and print blank cards.
        if (templateSource.Length == 0)
        {
            return new CardTemplatePreview(CardTemplateOutcome.EmptyTemplate, null, null);
        }

        try
        {
            return new CardTemplatePreview(CardTemplateOutcome.Succeeded,
                await renderSample(templateSource, cancellationToken), null);
        }
        catch (CardTemplateException exception)
        {
            return new CardTemplatePreview(CardTemplateOutcome.InvalidTemplate, null, exception.Message);
        }
    }

    /// <summary>
    /// A cheap early check, so a stale upload is not compiled first. A change committed during the compile is still
    /// caught by <see cref="FetchExpectedAsync"/>.
    /// </summary>
    private async Task<long> CurrentVersionAsync(CardTemplateKind kind, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return (await query.LoadAsync<CardTemplateDocument>(kind.StreamId, cancellationToken))?.Version ?? 0;
    }

    /// <returns>The stream, or <see langword="null"/> when its version is not <paramref name="expectedVersion"/>.</returns>
    /// <remarks>
    /// Version 0 is the stream before its first event, so the first upload starts the stream; two first uploads at
    /// the same time both pass this check, and the later commit is rejected when it starts the stream again.
    /// </remarks>
    private static async Task<IEventStream<CardTemplateDocument>?> FetchExpectedAsync(
        IDocumentSession session,
        CardTemplateKind kind,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        try
        {
            return await session.Events.FetchForWriting<CardTemplateDocument>(kind.StreamId, expectedVersion, cancellationToken);
        }
        catch (ConcurrencyException)
        {
            return null;
        }
    }

    private static async Task<CardTemplateResult> SaveAsync(IDocumentSession session, CardTemplateKind kind,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return CardTemplateResult.Failure(CardTemplateOutcome.StaleVersion);
            }
        }
        catch (Marten.Exceptions.ExistingStreamIdCollisionException)
        {
            return CardTemplateResult.Failure(CardTemplateOutcome.StaleVersion);
        }
        catch (Exception exception) when (exception is NpgsqlException or MartenCommandException)
        {
            return CardTemplateResult.Failure(CardTemplateOutcome.PersistenceFailed);
        }

        return CardTemplateResult.Success(await SummarizeAsync(session,
            await session.LoadAsync<CardTemplateDocument>(kind.StreamId, cancellationToken), cancellationToken));
    }

    private static async Task<CardTemplateSummary> SummarizeAsync(
        IQuerySession query,
        CardTemplateDocument? template,
        CancellationToken cancellationToken) =>
        template is { ContentId: not null }
            ? new CardTemplateSummary(false, await UserNameAsync(query, template.UploadedBy, cancellationToken),
                template.UploadedAtUtc, template.Version)
            : new CardTemplateSummary(true, null, null, template?.Version ?? 0);

    private static async Task<string?> UserNameAsync(IQuerySession query, string? actorId, CancellationToken cancellationToken) =>
        Guid.TryParse(actorId, out var accountId) &&
        await query.LoadAsync<AdministratorAccountDocument>(accountId, cancellationToken) is { } account
            ? account.UserName
            : actorId;
}
