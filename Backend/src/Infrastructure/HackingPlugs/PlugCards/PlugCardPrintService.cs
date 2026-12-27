using JasperFx.Events;
using Marten;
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
internal sealed class PlugCardPrintService(
    AttributedSessionFactory sessions,
    IPlugCardRenderer renderer,
    ICardTemplateService<PlugCardDocument> templates,
    TimeProvider timeProvider) : IPlugCardPrintService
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

        return await session.TrySaveChangesAsync(cancellationToken)
            ? Success(pdf)
            : Failure(PlugCardOutcome.ConcurrentChange);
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

    private static PlugCardPrintResult Success(byte[] pdf) => new(PlugCardOutcome.Succeeded, pdf);

    private static PlugCardPrintResult Failure(PlugCardOutcome outcome) => new(outcome, null);
}
