using Marten;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// An encryption is decided on the datapad's whole stream and committed with its client request id. One that loses the
/// commit to another change runs again on the datapad as that change left it, so of two characters who encrypt the same
/// item the second finds it locked.
/// </summary>
internal sealed class DatapadEncryptionService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    ICharacterGameFlagService gameFlags,
    IGameSettingsService<HackingSettings> hackingSettings,
    TimeProvider timeProvider) : IDatapadEncryptionService
{
    private const string Action = "datapad/encrypt-item";

    private const int Attempts = 5;

    public async Task<DatapadReaderResult<DatapadEncryptionLevels>> GetLevelsAsync(DatapadReader reader, Guid openingId,
        Guid itemId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var found = await OfferedAsync(session, reader, openingId, itemId, cancellationToken);
        if (found.Value is not { } offered)
        {
            return Failure<DatapadEncryptionLevels>(found.Outcome);
        }

        var streamId = DatapadEncryptionGames.StreamId(reader, itemId, offered.Item.Version);
        return Success(await FindStartedAsync(session, reader, streamId, offered, TimeSpan.MaxValue, cancellationToken)
            is { } started
            ? await ToLevelsAsync(reader, openingId, offered.Item, started.Game,
                DatapadEncryptionGames.GameId(streamId, started.Version), cancellationToken)
            : await ToLevelsAsync(reader, openingId, offered.Item, offered.Game, gameId: null, cancellationToken));
    }

    public async Task<DatapadReaderResult<DatapadEncryptionLevels>> StartAsync(DatapadReader reader, Guid openingId,
        Guid itemId, long version, TimeSpan played, CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
            var found = await OfferedAsync(session, reader, openingId, itemId, cancellationToken);
            if (found.Value is not { } offered)
            {
                return Failure<DatapadEncryptionLevels>(found.Outcome);
            }

            if (offered.Item.Version != version)
            {
                return Failure<DatapadEncryptionLevels>(DatapadReaderOutcome.ChangedSinceRead);
            }

            var notStarted = await ToLevelsAsync(reader, openingId, offered.Item, offered.Game, gameId: null,
                cancellationToken);
            if (notStarted.Choices.Count == 0)
            {
                return Success(notStarted);
            }

            var streamId = DatapadEncryptionGames.StreamId(reader, itemId, version);
            if (await FindStartedAsync(session, reader, streamId, offered, played, cancellationToken) is { } started)
            {
                return Success(await ToLevelsAsync(reader, openingId, offered.Item, started.Game,
                    DatapadEncryptionGames.GameId(streamId, started.Version), cancellationToken));
            }

            var replaced = await session.LoadAsync<DatapadEncryptionGameDocument>(streamId, cancellationToken);
            var streamVersion = (replaced?.Version ?? 0) + 1;
            session.Events.Append(streamId, streamVersion, new DatapadEncryptionStarted(streamId, offered.DatapadId,
                itemId, reader.CharacterId, offered.Game, timeProvider.GetUtcNow()));
            if (await session.TrySaveFirstAsync(cancellationToken))
            {
                return Success(await ToLevelsAsync(reader, openingId, offered.Item, offered.Game,
                    DatapadEncryptionGames.GameId(streamId, streamVersion), cancellationToken));
            }
        }

        return Failure<DatapadEncryptionLevels>(DatapadReaderOutcome.ConcurrentChange);
    }

    /// <param name="played">How much the player has played at most; the time since the start limits it too.</param>
    /// <returns>
    /// The game the character can go on with, or <see langword="null"/> when there is none, it was outgrown, or a new one is
    /// over sooner.
    /// </returns>
    private async Task<DatapadEncryptionGameDocument?> FindStartedAsync(IQuerySession session, DatapadReader reader,
        Guid streamId, OfferedDatapadEncryption offered, TimeSpan played, CancellationToken cancellationToken)
    {
        if (await session.LoadAsync<DatapadEncryptionGameDocument>(streamId, cancellationToken) is not { } started)
        {
            return null;
        }

        var lowestLevel = offered.Item.EffectiveLevel + 1;
        var ownLevel = await OwnLevelAsync(reader, cancellationToken);
        var sinceTheStart = timeProvider.GetUtcNow() - started.StartedAtUtc;
        var countedPlay = TimeSpan.FromTicks(Math.Clamp(played.Ticks, 0, Math.Max(0, sinceTheStart.Ticks)));
        return started.Game.IsOutgrownBy(offered.Game.Scope, lowestLevel, ownLevel)
            || started.Game.IsLongerThan(offered.Game, countedPlay, lowestLevel, ownLevel)
                ? null
                : started;
    }

    /// <summary>The open item, and the game that encrypting it now would start.</summary>
    private async Task<DatapadReaderResult<OfferedDatapadEncryption>> OfferedAsync(IQuerySession session,
        DatapadReader reader, Guid openingId, Guid itemId, CancellationToken cancellationToken)
    {
        if (await session.FindOpenedDatapadAsync(reader.CharacterSessionId, openingId, cancellationToken) is not { } datapad)
        {
            return Failure<OfferedDatapadEncryption>(DatapadReaderOutcome.NoLongerWorks);
        }

        if (!datapad.IsReadWrite)
        {
            return Failure<OfferedDatapadEncryption>(DatapadReaderOutcome.ReadOnly);
        }

        var access = await session.LoadAccessAsync(reader.CharacterId, datapad, timeProvider.GetUtcNow(), cancellationToken);
        if (EncryptableDatapadItem.Find(access, itemId) is not { } item)
        {
            return Failure<OfferedDatapadEncryption>(DatapadReaderOutcome.FileNotFound);
        }

        var settings = (await hackingSettings.GetAsync(cancellationToken)).Values;
        return Success(new OfferedDatapadEncryption(datapad.Id, item, new EncryptionGame(settings, access.ScopeOf(item))));
    }

    private async Task<DatapadEncryptionLevels> ToLevelsAsync(DatapadReader reader, Guid openingId,
        EncryptableDatapadItem item, EncryptionGame game, Guid? gameId, CancellationToken cancellationToken) =>
        new(openingId, item.Kind, item.Id, item.Name, gameId,
            game.Choices(item.EffectiveLevel + 1, await OwnLevelAsync(reader, cancellationToken)),
            game.Settings.MaxKeystrokesPerSecond, item.Version);

    public async Task<DatapadReaderResult<EncryptedDatapadItem>> EncryptAsync(DatapadReader reader,
        DatapadEncryption encryption, CancellationToken cancellationToken = default)
    {
        if (encryption.RequestId == Guid.Empty)
        {
            return Failure<EncryptedDatapadItem>(DatapadReaderOutcome.InvalidRequestId);
        }

        var request = ClientRequest.Create(reader.CharacterId, Action, encryption.RequestId, encryption);
        var ownLevel = await OwnLevelAsync(reader, cancellationToken);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await TryEncryptAsync(reader, encryption, request, ownLevel, cancellationToken) is { } outcome)
            {
                return outcome == DatapadReaderOutcome.Succeeded
                    ? Success(new EncryptedDatapadItem(encryption.ItemId, encryption.Level))
                    : Failure<EncryptedDatapadItem>(outcome);
            }
        }

        return Failure<EncryptedDatapadItem>(DatapadReaderOutcome.ConcurrentChange);
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<DatapadReaderOutcome?> TryEncryptAsync(DatapadReader reader, DatapadEncryption encryption,
        ClientRequest request, int ownLevel, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
        if (await KnownAsync(session, request, cancellationToken) is { } known)
        {
            return known;
        }

        if (await session.FindOpenedDatapadAsync(reader.CharacterSessionId, encryption.OpeningId, cancellationToken)
            is not { } opened)
        {
            return DatapadReaderOutcome.NoLongerWorks;
        }

        var stream = await session.Events.FetchForWriting<DatapadDocument>(opened.Id, cancellationToken);
        var datapad = stream.Aggregate ?? throw new InvalidOperationException("An opened datapad has a stream.");
        var access = await session.LoadAccessAsync(reader.CharacterId, datapad, timeProvider.GetUtcNow(), cancellationToken);
        var item = EncryptableDatapadItem.Find(access, encryption.ItemId);
        if (Refusal(datapad, item, encryption, ownLevel) is { } refusal)
        {
            // Another copy of this request may have encrypted the item after its id was looked up.
            return await KnownAsync(session, request, cancellationToken) ?? refusal;
        }

        if (await GameRefusalAsync(session, reader, encryption, access.ScopeOf(item!), cancellationToken) is { } unfinished)
        {
            return unfinished;
        }

        var openItemIds = access.OpenItemsWithin(item!.Id);
        stream.AppendOne(new DatapadItemEncrypted(datapad.Id, item.Kind, item.Id, item.Name, item.Level, encryption.Level,
            openItemIds, [.. openItemIds.Where(itemId => access.Find(itemId) is { IsPassed: true })],
            new DatapadPlayer(reader.CharacterId, reader.NetworkId, reader.DeviceId), timeProvider.GetUtcNow()));
        requests.SaveResult(session, request, new SavedClientRequest(item.Id, datapad.Version + 1));
        return await session.TrySaveFirstAsync(cancellationToken) ? DatapadReaderOutcome.Succeeded : null;
    }

    /// <returns>Why the character's game does not count, or <see langword="null"/> when it does.</returns>
    private async Task<DatapadReaderOutcome?> GameRefusalAsync(IQuerySession session, DatapadReader reader,
        DatapadEncryption encryption, EncryptionScope scope, CancellationToken cancellationToken)
    {
        var streamId = DatapadEncryptionGames.StreamId(reader, encryption.ItemId, encryption.Version);
        if (await session.LoadAsync<DatapadEncryptionGameDocument>(streamId, cancellationToken) is not { } started
            || (timeProvider.GetUtcNow() - started.StartedAtUtc).TotalSeconds < started.Game.Seconds(encryption.Level))
        {
            return DatapadReaderOutcome.EncryptionTooEarly;
        }

        return started.Game.IsOutgrownBy(scope, encryption.Level) ? DatapadReaderOutcome.EncryptionContentGrew : null;
    }

    /// <returns><see langword="null"/> for a request the server has not seen.</returns>
    private static async Task<DatapadReaderOutcome?> KnownAsync(IQuerySession session, ClientRequest request,
        CancellationToken cancellationToken) =>
        (await ClientRequestStore.FindAsync(session, request, cancellationToken)).Match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Repeated => DatapadReaderOutcome.Succeeded,
            ClientRequestMatch.Cancelled => DatapadReaderOutcome.RequestCancelled,
            _ => DatapadReaderOutcome.RequestIdInUse
        };

    /// <summary>An unknown item is answered like a locked one, so the answer does not tell what is behind a lock.</summary>
    private static DatapadReaderOutcome? Refusal(DatapadDocument datapad, EncryptableDatapadItem? item,
        DatapadEncryption encryption, int ownLevel) =>
        !datapad.IsReadWrite ? DatapadReaderOutcome.ReadOnly
        : item is null || item.Version != encryption.Version ? DatapadReaderOutcome.ChangedSinceRead
        : encryption.Level < EncryptionRules.MinimumLevel || encryption.Level > ownLevel ? DatapadReaderOutcome.LevelNotAllowed
        : encryption.Level <= item.EffectiveLevel ? DatapadReaderOutcome.ChangedSinceRead
        : null;

    private async Task<int> OwnLevelAsync(DatapadReader reader, CancellationToken cancellationToken) =>
        await gameFlags.GetLevelWithAccessAsync(reader.CharacterId, GameFlag.ImprovesCybersecurity, cancellationToken)
        ?? EncryptionRules.MinimumLevel;

    private static DatapadReaderResult<T> Success<T>(T value)
        where T : class => new(DatapadReaderOutcome.Succeeded, value);

    private static DatapadReaderResult<T> Failure<T>(DatapadReaderOutcome outcome)
        where T : class => new(outcome, null);
}
