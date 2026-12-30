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
/// Made-up things to hack, beside the real ones of every registered kind. What a success opens is recorded as one event in
/// the stream with the target's id; opening it again records nothing.
/// </summary>
public sealed class ChallengeTargets
{
    private readonly ConcurrentDictionary<Guid, ChallengeTargetState> states = [];
    private readonly ConcurrentDictionary<Guid, bool> made = [];
    private readonly ConcurrentDictionary<Guid, bool> unsavable = [];
    private Func<Task>? beforeNextFind;

    public void Register(IServiceCollection services)
    {
        foreach (var registered in services.Where(service => service.ServiceType == typeof(IChallengeTarget)).ToArray())
        {
            services.Remove(registered);
            services.AddSingleton<IChallengeTarget>(provider =>
            {
                var real = (IChallengeTarget)(registered.ImplementationFactory?.Invoke(provider)
                    ?? ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!));
                return new Target(real.Kind, this, real);
            });
        }

        // No feature lets characters track hackers yet.
        services.AddSingleton<IChallengeTarget>(new Target(HackingTarget.TrackedHacker, this, real: null));
    }

    public Guid Add(int level, int bonus = 0, string name = "Vault")
    {
        var targetId = Guid.NewGuid();
        made[targetId] = true;
        Change(targetId, level, bonus, name);
        return targetId;
    }

    public void Change(Guid targetId, int level, int bonus = 0, string name = "Vault") =>
        states[targetId] = new ChallengeTargetState(name, level, bonus);

    public void Remove(Guid targetId) => states.TryRemove(targetId, out _);

    /// <summary>Makes every opening of the target fail to save, once its stream is occupied.</summary>
    public void MakeUnsavable(Guid targetId) => unsavable[targetId] = true;

    /// <summary>Runs <paramref name="action"/> once, in the middle of the next command that looks a target up.</summary>
    public void BeforeNextFind(Func<Task> action) => beforeNextFind = action;

    public void Clear()
    {
        states.Clear();
        made.Clear();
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

    private async Task<ChallengeTargetState?> FindAsync(Guid targetId)
    {
        if (Interlocked.Exchange(ref beforeNextFind, null) is { } action)
        {
            await action();
        }

        return states.GetValueOrDefault(targetId);
    }

    private sealed class Target(HackingTarget kind, ChallengeTargets targets, IChallengeTarget? real) : IChallengeTarget
    {
        public HackingTarget Kind => kind;

        public Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
            CancellationToken cancellationToken) =>
            real is null || targets.made.ContainsKey(targetId)
                ? targets.FindAsync(targetId)
                : real.FindAsync(session, actor, targetId, cancellationToken);

        public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
            Guid? challengeId, CancellationToken cancellationToken)
        {
            if (real is not null && !targets.made.ContainsKey(targetId))
            {
                await real.OpenAsync(session, actor, targetId, state, challengeId, cancellationToken);
                return;
            }

            if (targets.unsavable.ContainsKey(targetId)
                || await session.Events.FetchStreamStateAsync(targetId, cancellationToken) is null)
            {
                Open(session, targetId);
            }
        }
    }
}
