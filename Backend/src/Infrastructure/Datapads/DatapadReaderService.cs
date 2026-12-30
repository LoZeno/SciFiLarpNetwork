using Marten;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

internal sealed class DatapadReaderService(
    AttributedSessionFactory sessions,
    DatapadCodes codes,
    IContentBlockService contentBlocks,
    IStorageCopyService copies,
    IGameSettingsService<HackingSettings> hackingSettings,
    TimeProvider timeProvider) : IDatapadReaderService
{
    public async Task<DatapadReaderResult<OpenedDatapad>> OpenAsync(DatapadReader reader, string? code,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
        var found = await codes.FindAsync(session, reader.CharacterId, code, cancellationToken);
        if (found.Value is not var (datapad, key))
        {
            return new DatapadReaderResult<OpenedDatapad>(found.Outcome, null, found.RetryAfter);
        }

        var openingId = Guid.NewGuid();
        session.Events.StartStream<DatapadOpeningDocument>(openingId, new DatapadOpened(openingId,
            reader.CharacterSessionId, reader.CharacterId, datapad.Id, key.AccessCode, key.CopyId, timeProvider.GetUtcNow()));
        await session.SaveChangesAsync(cancellationToken);
        return Success(OpenedDatapads.Read(await LoadAccessAsync(session, reader, datapad, cancellationToken), openingId));
    }

    public async Task<DatapadReaderResult<OpenedDatapad>> GetOpenedAsync(DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken = default) =>
        await FindOpenedAsync(reader, openingId, cancellationToken) is { } access
            ? Success(OpenedDatapads.Read(access, openingId))
            : Failure<OpenedDatapad>(DatapadReaderOutcome.NoLongerWorks);

    public async Task<DatapadReaderResult<OpenedDatapadFileDetails>> GetFileAsync(DatapadReader reader, Guid openingId,
        Guid fileId, CancellationToken cancellationToken = default)
    {
        if (await FindOpenedAsync(reader, openingId, cancellationToken) is not { } access)
        {
            return Failure<OpenedDatapadFileDetails>(DatapadReaderOutcome.NoLongerWorks);
        }

        return access.FindReadableFile(fileId) is { } file
            ? Success(new OpenedDatapadFileDetails(openingId, file.Id, file.Title, file.CreatedAtUtc,
                await contentBlocks.BuildAsync(file.Body, cancellationToken),
                await LessProtectedCopyAsync(reader, access, file.Id, cancellationToken),
                IsDecodingDue: access.IsOpenedByHack(file.Id) && !access.IsDecoded(file.Id), access.Datapad.IsReadWrite,
                file.Version))
            : Failure<OpenedDatapadFileDetails>(DatapadReaderOutcome.FileNotFound);
    }

    private async Task<LessProtectedCopy?> LessProtectedCopyAsync(DatapadReader reader, DatapadAccess access, Guid fileId,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.QuerySession();
        var storageLevel = await session.LoadStorageLevelAsync(reader.CharacterId, reader.NetworkId, cancellationToken);
        var settings = await hackingSettings.GetAsync(cancellationToken);
        return LessProtectedCopy.Of(access.Find(fileId)!.EffectiveLevel, storageLevel, settings.Values.ShowLevelsToHackers);
    }

    public async Task<StorageResult<SavedStorageItem>> SaveToStorageAsync(DatapadReader reader, Guid openingId,
        Guid fileId, Guid requestId, bool acceptsLessProtectedCopy, CancellationToken cancellationToken = default)
    {
        if (await FindOpenedAsync(reader, openingId, cancellationToken) is not { } access)
        {
            return new StorageResult<SavedStorageItem>(StorageOutcome.DatapadNoLongerWorks, null);
        }

        return access.FindReadableFile(fileId) is { } file
            ? await copies.CopyAsync(new StorageOwner(reader.CharacterId, reader.NetworkId), requestId,
                new StorageCopy(file.Title, WithoutLostMedia(file),
                    new StorageCopySource(StorageCopySourceKind.DatapadFile, file.Id),
                    acceptsLessProtectedCopy ? 0 : access.Find(file.Id)!.EffectiveLevel),
                cancellationToken)
            : new StorageResult<SavedStorageItem>(StorageOutcome.NotFound, null);
    }

    /// <summary>
    /// A restored file can place media removed from the library while it was deleted (SPEC-66). Media a file uses cannot be
    /// removed, so what it does not record as used is lost, and a copy keeps only its text.
    /// </summary>
    private static string WithoutLostMedia(StoredDatapadFile file) =>
        ContentBodyMedia.ReplaceWithText(file.Body, mediaId => !file.MediaIds.Contains(mediaId));

    public Task<DatapadReaderOutcome> MarkDecodedAsync(DatapadReader reader, Guid openingId, Guid fileId,
        CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(() => TryMarkDecodedAsync(reader, openingId, fileId, cancellationToken));

    private async Task<DatapadReaderOutcome> TryMarkDecodedAsync(DatapadReader reader, Guid openingId, Guid fileId,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
        if (await FindOpenedAsync(session, reader, openingId, cancellationToken) is not { } access)
        {
            return DatapadReaderOutcome.NoLongerWorks;
        }

        if (access.FindReadableFile(fileId) is null)
        {
            return DatapadReaderOutcome.FileNotFound;
        }

        var stream = await session.Events.FetchForWriting<DatapadAccessDocument>(
            DatapadAccess.StreamId(reader.CharacterId, access.Datapad.Id), cancellationToken);
        if (access.IsOpenedByHack(fileId) && stream.Aggregate?.DecodedFileIds.Contains(fileId) == false)
        {
            stream.AppendOne(new HackedDatapadFileDecoded(reader.CharacterId, access.Datapad.Id, fileId,
                timeProvider.GetUtcNow()));
            await session.SaveChangesAsync(cancellationToken);
        }

        return DatapadReaderOutcome.Succeeded;
    }

    private async Task<DatapadAccess?> FindOpenedAsync(DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.QuerySession();
        return await FindOpenedAsync(session, reader, openingId, cancellationToken);
    }

    private async Task<DatapadAccess?> FindOpenedAsync(IQuerySession session, DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken) =>
        await session.FindOpenedDatapadAsync(reader.CharacterSessionId, openingId, cancellationToken) is { } datapad
            ? await LoadAccessAsync(session, reader, datapad, cancellationToken)
            : null;

    private Task<DatapadAccess> LoadAccessAsync(IQuerySession session, DatapadReader reader, DatapadDocument datapad,
        CancellationToken cancellationToken) =>
        session.LoadAccessAsync(reader.CharacterId, datapad, timeProvider.GetUtcNow(), cancellationToken);

    private static DatapadReaderResult<T> Success<T>(T value)
        where T : class => new(DatapadReaderOutcome.Succeeded, value);

    private static DatapadReaderResult<T> Failure<T>(DatapadReaderOutcome outcome)
        where T : class => new(outcome, null);
}
