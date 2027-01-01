using Marten;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Starts breaches. All of a character's breaches of one network are in one stream, so two started at the same moment
/// cannot both be saved, and the later one ends the first.
/// </summary>
internal sealed class BreachStarts(
    HackingSessionEnds ends,
    ICharacterGameFlagService gameFlags,
    IGameSettingsService<HackingSettings> hackingSettings,
    TimeProvider timeProvider)
{
    /// <summary>
    /// Appends the start to <paramref name="session"/>, which the caller saves, with the end of an earlier breach of the
    /// same network by the same character. Nothing is appended when the network is already open in this hacking session.
    /// </summary>
    /// <param name="challengeId">The won challenge, or <see langword="null"/> when none was needed.</param>
    /// <returns>The new breach, or <see langword="null"/> when nothing was appended.</returns>
    public async Task<BreachStarted?> AppendAsync(IDocumentSession session, HackingSessionDocument hacking,
        NetworkDocument network, Guid? challengeId, CancellationToken cancellationToken)
    {
        var stream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(hacking.CharacterId, hacking.NetworkId), cancellationToken);
        if (stream.Aggregate.IsOpenIn(hacking.Id))
        {
            return null;
        }

        if (stream.Aggregate is { EndedAtUtc: null } earlier)
        {
            var earlierSession =
                await session.Events.FetchForWriting<HackingSessionDocument>(earlier.SessionId, cancellationToken);
            await ends.AppendEndAsync(session, earlierSession, stream, HackingSessionEndReason.BreachedAgain,
                refusal: null, cancellationToken);
        }

        var started = new BreachStarted(Guid.NewGuid(), hacking.CharacterId, network.Id, network.Name,
            network.ProtectionLevel, hacking.DeviceId, hacking.Id, challengeId, timeProvider.GetUtcNow(),
            await WatchAsync(session, hacking, cancellationToken));
        stream.AppendOne(started);
        return started;
    }

    private async Task<BreachWatch> WatchAsync(IQuerySession session, HackingSessionDocument hacking,
        CancellationToken cancellationToken)
    {
        var device = await session.LoadAsync<DeviceDocument>(hacking.DeviceId, cancellationToken)
                     ?? throw new InvalidOperationException("A hacking session ends when its device is unregistered.");
        var level = await gameFlags.GetLevelWithAccessAsync(hacking.CharacterId, GameFlag.ImprovesHacking, cancellationToken);
        var settings = (await hackingSettings.GetAsync(cancellationToken)).Values;
        return new BreachWatch(hacking.EventId, hacking.GameDay, level ?? 1, device.Name, settings.AlertIntervalMinutes,
            settings.AlertChancePerLevel, IsRemote: hacking.CharacterSessionId is not null);
    }
}
