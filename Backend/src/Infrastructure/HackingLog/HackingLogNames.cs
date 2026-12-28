using Marten;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Events.DeviceEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog.HackingLogDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingLog;

/// <summary>The present names of the characters, accounts, networks and devices in some entries.</summary>
internal sealed class HackingLogNames(
    IReadOnlyDictionary<Guid, HackingLogCharacter> characters,
    AdministratorNames administrators,
    IReadOnlyDictionary<Guid, string> networks,
    IReadOnlyDictionary<Guid, string> devices)
{
    public static async Task<HackingLogNames> LoadAsync(IQuerySession session,
        IReadOnlyCollection<HackingLogEntryDocument> entries, CancellationToken cancellationToken)
    {
        var characters = await session.LoadManyAsync<CharacterDocument>(cancellationToken,
            Ids(entries, entry => entry.CharacterId));
        var networks = await session.LoadManyAsync<NetworkDocument>(cancellationToken,
            Ids(entries, entry => entry.NetworkId));
        return new HackingLogNames(
            characters.ToDictionary(character => character.Id,
                character => new HackingLogCharacter(character.Id, character.Number, character.Name)),
            await AdministratorNames.LoadAsync(session, entries.Select(entry => entry.AdministratorId), cancellationToken),
            networks.ToDictionary(network => network.Id, network => network.Name),
            await DeviceNamesAsync(session, Ids(entries, entry => entry.DeviceId), cancellationToken));
    }

    public HackingLogEntry Describe(HackingLogEntryDocument entry) =>
        new(entry.Id,
            entry.OccurredAtUtc,
            entry.Kind,
            entry.CharacterId is { } characterId ? characters.GetValueOrDefault(characterId) : null,
            administrators.Describe(entry.AdministratorId),
            entry.Target,
            entry.TargetName,
            entry.NetworkId is { } networkId ? networks.GetValueOrDefault(networkId) : null,
            entry.DeviceId,
            entry.DeviceId is { } deviceId ? devices.GetValueOrDefault(deviceId) : null,
            entry.BreachId,
            entry.ChallengeId,
            entry.Failure,
            entry.Difficulty,
            entry.CharacterLevel,
            entry.PlugName);

    /// <summary>An unregistered device has no document any more, so its name comes from its registration.</summary>
    private static async Task<IReadOnlyDictionary<Guid, string>> DeviceNamesAsync(IQuerySession session, Guid[] deviceIds,
        CancellationToken cancellationToken)
    {
        var names = (await session.LoadManyAsync<DeviceDocument>(cancellationToken, deviceIds))
            .ToDictionary(device => device.Id, device => device.Name);
        Guid[] unregistered = [.. deviceIds.Where(deviceId => !names.ContainsKey(deviceId))];
        if (unregistered.Length > 0)
        {
            var registrations = await session.Events.QueryRawEventDataOnly<DeviceRegistered>()
                .Where(registered => unregistered.Contains(registered.DeviceId))
                .ToListAsync(cancellationToken);
            foreach (var registration in registrations)
            {
                names[registration.DeviceId] = registration.Name;
            }
        }

        return names;
    }

    private static Guid[] Ids(IEnumerable<HackingLogEntryDocument> entries, Func<HackingLogEntryDocument, Guid?> idOf) =>
        [.. entries.Select(idOf).OfType<Guid>().Distinct()];
}
