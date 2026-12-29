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
        if (await session.FindOpenedDatapadAsync(reader.CharacterSessionId, openingId, cancellationToken) is not { } datapad)
        {
            return Failure<DatapadEncryptionLevels>(DatapadReaderOutcome.NoLongerWorks);
        }

        if (!datapad.IsReadWrite)
        {
            return Failure<DatapadEncryptionLevels>(DatapadReaderOutcome.ReadOnly);
        }

        var access = await session.LoadAccessAsync(reader.CharacterId, datapad, timeProvider.GetUtcNow(), cancellationToken);
        if (EncryptableDatapadItem.Find(access, itemId) is not { } item)
        {
            return Failure<DatapadEncryptionLevels>(DatapadReaderOutcome.FileNotFound);
        }

        var settings = (await hackingSettings.GetAsync(cancellationToken)).Values;
        return Success(new DatapadEncryptionLevels(openingId, item.Kind, item.Id, item.Name, item.EffectiveLevel + 1,
            await OwnLevelAsync(reader, cancellationToken), settings.MaxKeystrokesPerSecond,
            settings.EncryptionSecondsPerLevel, item.Version));
    }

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

        var openItemIds = access.OpenItemsWithin(item!.Id);
        stream.AppendOne(new DatapadItemEncrypted(datapad.Id, item.Kind, item.Id, item.Name, item.Level, encryption.Level,
            openItemIds, [.. openItemIds.Where(itemId => access.Find(itemId) is { IsPassed: true })],
            new DatapadPlayer(reader.CharacterId, reader.NetworkId, reader.DeviceId), timeProvider.GetUtcNow()));
        requests.SaveResult(session, request, new SavedClientRequest(item.Id, datapad.Version + 1));
        return await session.TrySaveFirstAsync(cancellationToken) ? DatapadReaderOutcome.Succeeded : null;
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
