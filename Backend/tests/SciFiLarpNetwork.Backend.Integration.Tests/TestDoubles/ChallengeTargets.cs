using System.Collections.Concurrent;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

/// <summary>
/// Made-up things to hack, as a feature would register them. What a success opens is recorded as one event in the stream
/// with the target's id; opening it again records nothing.
/// </summary>
public sealed class ChallengeTargets
{
    private static readonly HackingTarget[] Kinds = [HackingTarget.Datapad, HackingTarget.Network, HackingTarget.TrackedHacker];

    private readonly ConcurrentDictionary<Guid, ChallengeTargetLevel> levels = [];
    private readonly ConcurrentDictionary<Guid, bool> unsavable = [];
    private Func<Task>? beforeNextFind;

    public void Register(IServiceCollection services)
    {
        foreach (var kind in Kinds)
        {
            services.AddSingleton<IChallengeTarget>(new Target(kind, this));
        }
    }

    public Guid Add(int level, int bonus = 0)
    {
        var targetId = Guid.NewGuid();
        Change(targetId, level, bonus);
        return targetId;
    }

    public void Change(Guid targetId, int level, int bonus = 0) => levels[targetId] = new ChallengeTargetLevel(level, bonus);

    public void Remove(Guid targetId) => levels.TryRemove(targetId, out _);

    /// <summary>Makes every opening of the target fail to save, once its stream is occupied.</summary>
    public void MakeUnsavable(Guid targetId) => unsavable[targetId] = true;

    /// <summary>Runs <paramref name="action"/> once, in the middle of the next command that looks a target up.</summary>
    public void BeforeNextFind(Func<Task> action) => beforeNextFind = action;

    public void Clear()
    {
        levels.Clear();
        unsavable.Clear();
        beforeNextFind = null;
    }

    /// <summary>Records that the target was opened, as a success does.</summary>
    public static void Open(IDocumentSession session, Guid targetId)
    {
        var name = $"Opened {targetId:D}";
        session.Events.StartStream<ConditionDocument>(targetId,
            new ConditionCreated(targetId, name, name, "Stands for what a success opens", DateTimeOffset.UtcNow));
    }

    private async Task<ChallengeTargetLevel?> FindAsync(Guid targetId)
    {
        if (Interlocked.Exchange(ref beforeNextFind, null) is { } action)
        {
            await action();
        }

        return levels.GetValueOrDefault(targetId);
    }

    private sealed class Target(HackingTarget kind, ChallengeTargets targets) : IChallengeTarget
    {
        public HackingTarget Kind => kind;

        public Task<ChallengeTargetLevel?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
            CancellationToken cancellationToken) =>
            targets.FindAsync(targetId);

        public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, Guid? challengeId,
            CancellationToken cancellationToken)
        {
            if (targets.unsavable.ContainsKey(targetId)
                || await session.Events.FetchStreamStateAsync(targetId, cancellationToken) is null)
            {
                Open(session, targetId);
            }
        }
    }
}
