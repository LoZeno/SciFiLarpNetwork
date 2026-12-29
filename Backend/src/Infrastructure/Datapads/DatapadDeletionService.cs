using Marten;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// A delete is decided on the datapad's whole stream and committed with its client request id. One that loses the commit to
/// another change runs again on the datapad as that change left it, so a datapad turned read-only stops deletes at once.
/// </summary>
internal sealed class DatapadDeletionService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    TimeProvider timeProvider) : IDatapadDeletionService
{
    private const string Action = "datapad/delete-item";

    private const int Attempts = 5;

    public async Task<DatapadReaderOutcome> DeleteAsync(DatapadReader reader, DatapadDeletion deletion,
        CancellationToken cancellationToken = default)
    {
        if (deletion.RequestId == Guid.Empty)
        {
            return DatapadReaderOutcome.InvalidRequestId;
        }

        var request = ClientRequest.Create(reader.CharacterId, Action, deletion.RequestId, deletion);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await TryDeleteAsync(reader, deletion, request, cancellationToken) is { } answer)
            {
                return answer;
            }
        }

        return DatapadReaderOutcome.ConcurrentChange;
    }

    public async Task<DatapadReaderResult<ClosedDatapadDeletion>> CloseRequestAsync(DatapadReader reader, Guid requestId,
        CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return new DatapadReaderResult<ClosedDatapadDeletion>(DatapadReaderOutcome.InvalidRequestId, null);
        }

        var first = await requests.CloseAsync(reader.CharacterId, Action, requestId, cancellationToken);
        return new DatapadReaderResult<ClosedDatapadDeletion>(DatapadReaderOutcome.Succeeded,
            new ClosedDatapadDeletion(first?.RecordId));
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<DatapadReaderOutcome?> TryDeleteAsync(DatapadReader reader, DatapadDeletion deletion,
        ClientRequest request, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
        if (await KnownAsync(session, request, cancellationToken) is { } known)
        {
            return known;
        }

        if (await session.FindOpenedDatapadAsync(reader.CharacterSessionId, deletion.OpeningId, cancellationToken)
            is not { } opened)
        {
            return DatapadReaderOutcome.NoLongerWorks;
        }

        var stream = await session.Events.FetchForWriting<DatapadDocument>(opened.Id, cancellationToken);
        var datapad = stream.Aggregate ?? throw new InvalidOperationException("An opened datapad has a stream.");
        var access = await session.LoadAccessAsync(reader.CharacterId, datapad, timeProvider.GetUtcNow(), cancellationToken);
        if (Refusal(access, deletion) is { } refusal)
        {
            // Another copy of this request may have deleted the item after its id was looked up.
            return await KnownAsync(session, request, cancellationToken) ?? refusal;
        }

        stream.AppendOne(Removal(datapad, deletion,
            new DatapadPlayer(reader.CharacterId, reader.NetworkId, reader.DeviceId)));
        requests.SaveResult(session, request, new SavedClientRequest(deletion.ItemId, datapad.Version + 1));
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

    /// <summary>An item behind a lock is answered like one that never existed, whatever version the request names.</summary>
    private static DatapadReaderOutcome? Refusal(DatapadAccess access, DatapadDeletion deletion)
    {
        var datapad = access.Datapad;
        if (!datapad.IsReadWrite)
        {
            return DatapadReaderOutcome.ReadOnly;
        }

        var (version, isRemoved) = deletion.IsFolder
            ? datapad.Folders.Where(folder => folder.Id == deletion.ItemId)
                .Select(folder => ((long?)folder.Version, folder.IsRemoved)).FirstOrDefault()
            : datapad.Files.Where(file => file.Id == deletion.ItemId)
                .Select(file => ((long?)file.Version, file.IsRemoved)).FirstOrDefault();
        return isRemoved ? DatapadReaderOutcome.ChangedSinceRead
            : version is null || access.Find(deletion.ItemId) is not { IsOpen: true } ? DatapadReaderOutcome.FileNotFound
            : version != deletion.Version ? DatapadReaderOutcome.ChangedSinceRead
            : ContentTree.CheckRemoval(DatapadTrees.CurrentNodes(datapad), deletion.ItemId) == ContentTreeProblem.FolderNotEmpty
                ? DatapadReaderOutcome.FolderNotEmpty
            : null;
    }

    private object Removal(DatapadDocument datapad, DatapadDeletion deletion, DatapadPlayer player)
    {
        var now = timeProvider.GetUtcNow();
        return deletion.IsFolder
            ? new DatapadFolderRemoved(datapad.Id, deletion.ItemId,
                datapad.Folders.Single(folder => folder.Id == deletion.ItemId).Name, player, now)
            : new DatapadFileRemoved(datapad.Id, deletion.ItemId,
                datapad.Files.Single(file => file.Id == deletion.ItemId).Title, player, now);
    }
}
