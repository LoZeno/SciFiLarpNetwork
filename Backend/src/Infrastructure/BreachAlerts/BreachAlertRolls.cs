using Marten;
using SciFiLarpNetwork.Backend.Application.BreachAlerts;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;

/// <summary>Rolls for the defenders of a breached network, and raises the alerts of those who notice (SPEC-70).</summary>
internal sealed class BreachAlertRolls(ICharacterGameFlagService gameFlags, IAlertDice dice, TimeProvider timeProvider)
{
    /// <summary>
    /// Gives each defender without an alert for the breach one roll for every interval that the hacker's time in the network
    /// passed, and appends the alerts to <paramref name="session"/>, which the caller saves.
    /// </summary>
    /// <param name="before">The hacker's time in the network this game day, before it grew.</param>
    /// <param name="after">The same time now.</param>
    public async Task RollAsync(IDocumentSession session, BreachDocument breach, TimeSpan before, TimeSpan after,
        CancellationToken cancellationToken)
    {
        if (breach.Watch is not { AlertChancePerLevel: > 0 } watch
            || AlertChance.IntervalsPassed(before, after, watch.AlertIntervalMinutes) is not (> 0 and var rolls))
        {
            return;
        }

        var hacker = await session.LoadAsync<CharacterDocument>(breach.CharacterId, cancellationToken);
        var levels = await gameFlags.GetLevelsWithAccessAsync(
            await FindUnalertedAsync(session, breach, watch.EventId, cancellationToken),
            GameFlag.ImprovesCybersecurity, cancellationToken);
        foreach (var (defenderId, level) in levels)
        {
            if (IsNoticed(rolls, AlertChance.Percent(watch.AlertChancePerLevel, level)))
            {
                var alertId = BreachAlertIds.Alert(breach.BreachId, defenderId);
                session.Events.StartStream<BreachAlertDocument>(alertId, new BreachAlertRaised(alertId, defenderId,
                    breach.BreachId, breach.CharacterId, hacker!.Name, breach.NetworkId, watch.EventId, watch.GameDay,
                    breach.DeviceId, watch.DeviceName, watch.IsRemote, timeProvider.GetUtcNow()));
            }
        }
    }

    private bool IsNoticed(int rolls, int chancePercent) =>
        Enumerable.Range(0, rolls).Any(_ => dice.Roll() < chancePercent);

    /// <returns>The Active characters with the network, other than the hacker, that are registered for any day of the event and
    /// have no alert for the breach.</returns>
    private static async Task<IReadOnlyList<Guid>> FindUnalertedAsync(IQuerySession session, BreachDocument breach,
        Guid eventId, CancellationToken cancellationToken)
    {
        var larpEvent = await session.LoadAsync<LarpEventDocument>(eventId, cancellationToken);
        var alerted = await session.Query<BreachAlertDocument>()
            .Where(alert => alert.BreachId == breach.BreachId)
            .Select(alert => alert.DefenderId)
            .ToListAsync(cancellationToken);
        Guid[] candidates =
        [
            .. (larpEvent?.Participants ?? []).Select(participant => participant.CharacterId)
                .Where(characterId => characterId != breach.CharacterId && !alerted.Contains(characterId))
        ];
        if (candidates.Length == 0)
        {
            return [];
        }

        var defaultNetworkId = await session.LoadDefaultNetworkIdAsync(cancellationToken);
        return
        [
            .. (await session.LoadManyAsync<CharacterDocument>(cancellationToken, candidates))
                .Where(character => character is { Status: CharacterStatus.Active, IsArchived: false }
                                    && new CharacterNetworkSet(character.NetworkIds, character.HasDefaultNetwork)
                                        .Held(defaultNetworkId).Contains(breach.NetworkId))
                .Select(character => character.Id)
        ];
    }
}
