using System.Collections.Concurrent;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches;

namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

/// <summary>
/// Made-up stories inside breached networks, as a feature would register them: they show their media and can be copied
/// only while open.
/// </summary>
public sealed class StolenSources : IBreachMediaSource, IBreachCopySource
{
    private readonly ConcurrentDictionary<Guid, Source> sources = [];

    public HackingTarget Kind => HackingTarget.NewsStory;

    public void Register(IServiceCollection services)
    {
        services.AddSingleton<IBreachMediaSource>(this);
        services.AddSingleton<IBreachCopySource>(this);
    }

    public Guid Add(string title = "Orders", string body = "Hold the dock.", bool isOpen = true, params Guid[] mediaIds)
    {
        var sourceId = Guid.NewGuid();
        sources[sourceId] = new Source(new BreachCopy(title, body,
            new BreachedItem(Kind, sourceId, Guid.NewGuid(), "#raven@enemy", title, $"{title} · #raven@enemy", 0)), isOpen, mediaIds);
        return sourceId;
    }

    public void Clear() => sources.Clear();

    public Task<bool> ShowsAsync(IQuerySession session, OpenBreach breach, Guid mediaId, CancellationToken cancellationToken) =>
        Task.FromResult(sources.Values.Any(source => source.IsOpen && source.MediaIds.Contains(mediaId)));

    public Task<BreachCopy?> FindAsync(IQuerySession session, OpenBreach breach, BreachCopyRequest request,
        CancellationToken cancellationToken) =>
        Task.FromResult(sources.GetValueOrDefault(request.SourceId) is { IsOpen: true } source ? source.Copy : null);

    private sealed record Source(BreachCopy Copy, bool IsOpen, Guid[] MediaIds);
}
