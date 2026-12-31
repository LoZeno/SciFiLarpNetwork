using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// A copy is decided on the datapad's whole stream and committed with its client request id. One that loses the commit to
/// another change runs again on the datapad as that change left it.
/// </summary>
internal sealed class BreachCopyService(
    AttributedSessionFactory sessions,
    IEnumerable<IBreachCopySource> sources,
    ClientRequestStore requests,
    MediaReferences mediaReferences,
    TimeProvider timeProvider) : IBreachCopyService
{
    private const string Action = "breach/copy-to-datapad";

    private const int Attempts = 5;

    public async Task<DatapadReaderResult<BreachDatapad>> CopyAsync(OpenBreach breach, BreachCopyRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.RequestId == Guid.Empty)
        {
            return Failure(DatapadReaderOutcome.InvalidRequestId);
        }

        var clientRequest = ClientRequest.Create(breach.CharacterId, Action, request.RequestId,
            new { breach.BreachId, request });
        try
        {
            for (var attempt = 0; attempt < Attempts; attempt++)
            {
                if (await TryCopyAsync(breach, request, clientRequest, cancellationToken) is { } answer)
                {
                    return answer;
                }
            }
        }
        catch (Exception exception) when (exception.IsLockTimeout())
        {
            // Nothing was written, and another wait could outlast the web client's, so the hacker copies again instead.
        }

        return Failure(DatapadReaderOutcome.ConcurrentChange);
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<DatapadReaderResult<BreachDatapad>?> TryCopyAsync(OpenBreach breach, BreachCopyRequest request,
        ClientRequest clientRequest, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        if (await KnownAsync(session, clientRequest, cancellationToken) is { } known)
        {
            return known;
        }

        // Written to as well, so that no copy is saved at the same moment as the end of its breach.
        var breachStream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
        var open = breachStream.Aggregate;
        if (!open.IsStillOpen(breach))
        {
            return Failure(DatapadReaderOutcome.BreachEnded);
        }

        var source = sources.SingleOrDefault(source => source.Kind == request.Source);
        if (source is null || await source.FindAsync(session, breach, request, cancellationToken) is not { } copy)
        {
            return Failure(DatapadReaderOutcome.FileNotFound);
        }

        if (open.CopyDatapad is not { } key || await session.FindWorkingDatapadAsync(key, cancellationToken) is null)
        {
            return Failure(DatapadReaderOutcome.NoLongerWorks);
        }

        var stream = await session.Events.FetchForWriting<DatapadDocument>(key.DatapadId, cancellationToken);
        var datapad = stream.Aggregate ?? throw new InvalidOperationException("A working datapad has a stream.");
        if (Refusal(datapad) is { } refusal)
        {
            // Another copy of this request may have filled the datapad after its id was looked up.
            return await KnownAsync(session, clientRequest, cancellationToken) ?? Failure(refusal);
        }

        breachStream.AppendOne(new BreachItemCopied(breach.BreachId, breach.CharacterId, breach.NetworkId, open.DeviceId,
            copy.Source, datapad.Id, timeProvider.GetUtcNow(), copy.AttachmentTitle));
        stream.AppendOne(await FileOfAsync(session, datapad, copy, cancellationToken));
        requests.SaveResult(session, clientRequest, new SavedClientRequest(datapad.Id, datapad.Version + 1));
        return await session.TrySaveFirstAsync(cancellationToken) ? Success(datapad) : null;
    }

    private static DatapadReaderOutcome? Refusal(DatapadDocument datapad) =>
        !datapad.IsReadWrite ? DatapadReaderOutcome.ReadOnly
        : datapad.HackingDifficulty > 0 ? DatapadReaderOutcome.Encrypted
        : DatapadTrees.CurrentNodes(datapad).Count >= ContentTree.MaximumNodes ? DatapadReaderOutcome.Full
        : null;

    private async Task<DatapadFileAdded> FileOfAsync(IDocumentSession session, DatapadDocument datapad, BreachCopy copy,
        CancellationToken cancellationToken)
    {
        var topNames = DatapadTrees.CurrentNodes(datapad)
            .Where(node => node.ParentId is null)
            .Select(node => node.NormalizedName)
            .ToHashSet(StringComparer.Ordinal);
        var title = StorageRules.CopyTitle(copy.Title, topNames);
        var fileId = Guid.NewGuid();
        var (invalid, embeds) = StorageBodies.CheckCopied(copy.Body);
        if (invalid is not null || !ContentTree.IsValidName(title)
            || await mediaReferences.PlaceAsync(session, MediaUser.Datapads, fileId, embeds, [], cancellationToken) is not null)
        {
            throw new InvalidOperationException("The source of a stolen copy broke the datapad file rules.");
        }

        return new DatapadFileAdded(datapad.Id, fileId, null, title, ContentTree.Normalize(title), copy.Body, 0,
            StorageBodies.MediaIds(embeds), timeProvider.GetUtcNow());
    }

    /// <returns><see langword="null"/> for a request the server has not seen.</returns>
    private static async Task<DatapadReaderResult<BreachDatapad>?> KnownAsync(IQuerySession session, ClientRequest request,
        CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Repeated when first is not null
                && await session.LoadAsync<DatapadDocument>(first.RecordId, cancellationToken) is { } datapad =>
                Success(datapad),
            ClientRequestMatch.Cancelled => Failure(DatapadReaderOutcome.RequestCancelled),
            _ => Failure(DatapadReaderOutcome.RequestIdInUse)
        };
    }

    private static DatapadReaderResult<BreachDatapad> Success(DatapadDocument datapad) =>
        new(DatapadReaderOutcome.Succeeded, new BreachDatapad(datapad.Name));

    private static DatapadReaderResult<BreachDatapad> Failure(DatapadReaderOutcome outcome) => new(outcome, null);
}
