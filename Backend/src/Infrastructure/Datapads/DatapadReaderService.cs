using Marten;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

internal sealed class DatapadReaderService(
    AttributedSessionFactory sessions,
    WrongAccessCodeLimit wrongCodes,
    ScannedCards cards,
    IContentBlockService contentBlocks,
    IStorageCopyService copies,
    TimeProvider timeProvider) : IDatapadReaderService
{
    public Task<DatapadReaderResult<OpenedDatapad>> OpenAsync(DatapadReader reader, string? code,
        CancellationToken cancellationToken = default) =>
        CopyQrCodes.Normalize(code) is { } qrCode ? OpenByCardAsync(reader, qrCode, cancellationToken)
        : DatapadAccessCodes.IsValid(code) ? OpenByAccessCodeAsync(reader, DatapadAccessCodes.Normalize(code!), cancellationToken)
        : Task.FromResult(Failure<OpenedDatapad>(DatapadReaderOutcome.CodeNotRecognized));

    /// <summary>QR codes are too long to guess, so they are never limited.</summary>
    private async Task<DatapadReaderResult<OpenedDatapad>> OpenByCardAsync(DatapadReader reader, string qrCode,
        CancellationToken cancellationToken)
    {
        var card = await cards.FindAsync(qrCode, cancellationToken);
        if (card.Copy is not { Kind: CopySubjectKind.Datapad } copy)
        {
            return Failure<OpenedDatapad>(
                card.IsKnown ? DatapadReaderOutcome.NotADatapad : DatapadReaderOutcome.CodeNotRecognized);
        }

        await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
        return copy.IsActive && await session.LoadAsync<DatapadDocument>(copy.SubjectId, cancellationToken) is { } datapad
            ? await RecordOpeningAsync(session, reader, datapad, accessCode: null, copy.CopyId, cancellationToken)
            : Failure<OpenedDatapad>(DatapadReaderOutcome.NoLongerWorks);
    }

    private async Task<DatapadReaderResult<OpenedDatapad>> OpenByAccessCodeAsync(DatapadReader reader, string accessCode,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
        var datapad = await session.Query<DatapadDocument>()
            .FirstOrDefaultAsync(datapad => datapad.AccessCode == accessCode, cancellationToken);
        if (wrongCodes.WaitFor(reader.CharacterId, isKnownCode: datapad is not null) is { } wait)
        {
            return new DatapadReaderResult<OpenedDatapad>(DatapadReaderOutcome.TooManyAttempts, null, wait);
        }

        return datapad is null
            ? Failure<OpenedDatapad>(DatapadReaderOutcome.CodeNotRecognized)
            : await RecordOpeningAsync(session, reader, datapad, accessCode, copyId: null, cancellationToken);
    }

    private async Task<DatapadReaderResult<OpenedDatapad>> RecordOpeningAsync(IDocumentSession session, DatapadReader reader,
        DatapadDocument datapad, string? accessCode, Guid? copyId, CancellationToken cancellationToken)
    {
        var openingId = Guid.NewGuid();
        session.Events.StartStream<DatapadOpeningDocument>(openingId, new DatapadOpened(openingId,
            reader.CharacterSessionId, reader.CharacterId, datapad.Id, accessCode, copyId, timeProvider.GetUtcNow()));
        await session.SaveChangesAsync(cancellationToken);
        return Success(OpenedDatapads.Read(datapad, openingId));
    }

    public async Task<DatapadReaderResult<OpenedDatapad>> GetOpenedAsync(DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken = default) =>
        await FindOpenedAsync(reader, openingId, cancellationToken) is { } datapad
            ? Success(OpenedDatapads.Read(datapad, openingId))
            : Failure<OpenedDatapad>(DatapadReaderOutcome.NoLongerWorks);

    public async Task<DatapadReaderResult<OpenedDatapadFileDetails>> GetFileAsync(DatapadReader reader, Guid openingId,
        Guid fileId, CancellationToken cancellationToken = default)
    {
        if (await FindOpenedAsync(reader, openingId, cancellationToken) is not { } datapad)
        {
            return Failure<OpenedDatapadFileDetails>(DatapadReaderOutcome.NoLongerWorks);
        }

        return OpenedDatapads.FindReadableFile(datapad, fileId) is { } file
            ? Success(new OpenedDatapadFileDetails(openingId, file.Id, file.Title, file.CreatedAtUtc,
                await contentBlocks.BuildAsync(file.Body, cancellationToken)))
            : Failure<OpenedDatapadFileDetails>(DatapadReaderOutcome.FileNotFound);
    }

    public async Task<StorageResult<SavedStorageItem>> SaveToStorageAsync(DatapadReader reader, Guid openingId,
        Guid fileId, Guid requestId, CancellationToken cancellationToken = default)
    {
        if (await FindOpenedAsync(reader, openingId, cancellationToken) is not { } datapad)
        {
            return new StorageResult<SavedStorageItem>(StorageOutcome.DatapadNoLongerWorks, null);
        }

        return OpenedDatapads.FindReadableFile(datapad, fileId) is { } file
            ? await copies.CopyAsync(new StorageOwner(reader.CharacterId, reader.NetworkId), requestId,
                new StorageCopy(file.Title, file.Body, new StorageCopySource(StorageCopySourceKind.DatapadFile, file.Id)),
                cancellationToken)
            : new StorageResult<SavedStorageItem>(StorageOutcome.NotFound, null);
    }

    private async Task<DatapadDocument?> FindOpenedAsync(DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.QuerySession();
        var opening = await session.LoadAsync<DatapadOpeningDocument>(openingId, cancellationToken);
        if (opening is null || opening.CharacterSessionId != reader.CharacterSessionId)
        {
            return null;
        }

        var datapad = await session.LoadAsync<DatapadDocument>(opening.DatapadId, cancellationToken);
        var stillWorks = opening.CopyId is { } copyId
            ? await session.LoadAsync<CopyDocument>(copyId, cancellationToken) is { IsActive: true }
            : datapad?.AccessCode == opening.AccessCode;
        return stillWorks ? datapad : null;
    }

    private static DatapadReaderResult<T> Success<T>(T value)
        where T : class => new(DatapadReaderOutcome.Succeeded, value);

    private static DatapadReaderResult<T> Failure<T>(DatapadReaderOutcome outcome)
        where T : class => new(outcome, null);
}
