using JasperFx;
using JasperFx.Events;
using Marten;
using Marten.Exceptions;
using Microsoft.Extensions.Logging;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.PlugCards;

/// <summary>
/// A print fetches every plug for writing before Typst runs and saves only after the PDF is made, so a failed render, or a
/// plug used meanwhile, leaves the printed cards working.
/// </summary>
internal sealed partial class PlugCardPrintService(
    AttributedSessionFactory sessions,
    IPlugCardRenderer renderer,
    ICardTemplateService<PlugCardDocument> templates,
    TimeProvider timeProvider,
    ILogger<PlugCardPrintService> logger) : IPlugCardPrintService
{
    public async Task<PlugCardPrintResult> PrintAsync(IReadOnlyList<Guid> plugIds, PlugCardTexts texts,
        CancellationToken cancellationToken = default)
    {
        Guid[] distinctIds = [.. plugIds.Distinct()];
        if (FindRefusal(distinctIds) is { } refusal)
        {
            return Failure(refusal);
        }

        await using var session = sessions.OpenSession();
        var streams = new List<IEventStream<HackingPlugDocument>>(distinctIds.Length);
        var cards = new List<PlugCard>(distinctIds.Length);
        foreach (var plugId in distinctIds)
        {
            var stream = await session.Events.FetchForWriting<HackingPlugDocument>(plugId, cancellationToken);
            if (stream.Aggregate is not { } plug)
            {
                return Failure(PlugCardOutcome.UnknownPlugs);
            }

            var code = PlugCodeText.Text.Create();
            session.Store(new HackingPlugSecretDocument(plugId, SecretTokens.HashSecret(code)));
            streams.Add(stream);
            cards.Add(Card(plug, GroupedCodeText.Format(code)));
        }

        var pdf = await RenderAsync(texts, cards, cancellationToken);
        var now = timeProvider.GetUtcNow();
        foreach (var stream in streams)
        {
            stream.AppendOne(new HackingPlugCodeRegenerated(stream.Id, now));
        }

        return await SaveAsync(session, cards.Count, cancellationToken) is { } outcome ? Failure(outcome) : Success(pdf);
    }

    public async Task<PlugCardPrintResult> PreviewAsync(IReadOnlyList<Guid> plugIds, PlugCardTexts texts,
        CancellationToken cancellationToken = default)
    {
        Guid[] distinctIds = [.. plugIds.Distinct()];
        if (FindRefusal(distinctIds) is { } refusal)
        {
            return Failure(refusal);
        }

        await using var query = sessions.QuerySession();
        var plugs = (await query.LoadManyAsync<HackingPlugDocument>(cancellationToken, distinctIds))
            .ToDictionary(plug => plug.Id);
        return plugs.Count < distinctIds.Length
            ? Failure(PlugCardOutcome.UnknownPlugs)
            : Success(await RenderAsync(texts,
                [.. distinctIds.Select(id => Card(plugs[id], IPlugCardPrintService.SampleCode))], cancellationToken));
    }

    private static PlugCardOutcome? FindRefusal(Guid[] plugIds) =>
        plugIds.Length switch
        {
            0 => PlugCardOutcome.NoPlugsSelected,
            > IPlugCardPrintService.MaxCards => PlugCardOutcome.TooManyPlugs,
            _ => null
        };

    private static PlugCard Card(HackingPlugDocument plug, string code) =>
        new(plug.Name, plug.Power, plug.UsageMode, plug.RemainingUses, code);

    private async Task<byte[]> RenderAsync(PlugCardTexts texts, IReadOnlyList<PlugCard> cards,
        CancellationToken cancellationToken) =>
        await renderer.RenderAsync(new PlugCardDocument(texts, cards), await templates.GetSourceAsync(cancellationToken),
            cancellationToken);

    /// <returns>Why nothing was saved, or <see langword="null"/> when the codes were saved.</returns>
    /// <remarks>
    /// A database failure is logged with its SQL state but no command parameters, so no code hash reaches the log.
    /// </remarks>
    private async Task<PlugCardOutcome?> SaveAsync(IDocumentSession session, int cardCount, CancellationToken cancellationToken)
    {
        try
        {
            await session.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (ConcurrencyException)
        {
            return PlugCardOutcome.ConcurrentChange;
        }
        catch (Exception exception) when (exception is NpgsqlException or MartenCommandException)
        {
            var sqlState = (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState;
            LogNotSaved(exception, cardCount, exception.GetType().Name, sqlState ?? "none");
            return PlugCardOutcome.NotSaved;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "The codes of {CardCount} plug cards were not saved: {Failure} (SQL state {SqlState}).")]
    private partial void LogNotSaved(Exception exception, int cardCount, string failure, string sqlState);

    private static PlugCardPrintResult Success(byte[] pdf) => new(PlugCardOutcome.Succeeded, pdf);

    private static PlugCardPrintResult Failure(PlugCardOutcome outcome) => new(outcome, null);
}
