using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>Runs the commands of game masters on the folders and files of a datapad.</summary>
internal sealed class DatapadChanges(AttributedSessionFactory sessions)
{
    public Task<DatapadResult<DatapadDetails>> RunAsync(
        Guid datapadId,
        Func<IEventStream<DatapadDocument>, DatapadDocument, DatapadResult<DatapadDetails>?> decide,
        CancellationToken cancellationToken) =>
        RunAsync(datapadId, (_, stream, datapad) => Task.FromResult(decide(stream, datapad)), cancellationToken);

    /// <summary>
    /// Runs a command on the datapad as it is now. <paramref name="decide"/> answers at once, or appends its event and
    /// answers <see langword="null"/> to have it committed. When the commit loses to another command on the datapad or
    /// its media, nothing was written and the whole command runs again on the datapad as that command left it, so only a
    /// change to the same folder or file, or a tree rule that now fails, refuses it. Each lost commit means another
    /// command was saved, so the runs always end.
    /// </summary>
    public async Task<DatapadResult<DatapadDetails>> RunAsync(
        Guid datapadId,
        Func<IDocumentSession, IEventStream<DatapadDocument>, DatapadDocument, Task<DatapadResult<DatapadDetails>?>> decide,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            await using var session = sessions.OpenSession();
            var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
            if (stream.Aggregate is not { } datapad)
            {
                return DatapadResult<DatapadDetails>.Failure(DatapadOutcome.NotFound);
            }

            if (await decide(session, stream, datapad) is { } answer)
            {
                return answer;
            }

            if (await session.TrySaveChangesAsync(cancellationToken))
            {
                var saved = await session.LoadAsync<DatapadDocument>(datapadId, CancellationToken.None);
                return DatapadResult<DatapadDetails>.Success(DatapadTrees.ToDetails(saved!));
            }
        }
    }

    public static DatapadOutcome? ToOutcome(ContentTreeProblem problem) =>
        problem switch
        {
            ContentTreeProblem.UnknownFolder => DatapadOutcome.UnknownFolder,
            ContentTreeProblem.NameAlreadyUsed => DatapadOutcome.NameUsedInFolder,
            ContentTreeProblem.MoveIntoItself => DatapadOutcome.MoveIntoItself,
            ContentTreeProblem.TooManyNodes => DatapadOutcome.TooManyItems,
            ContentTreeProblem.FolderNotEmpty => DatapadOutcome.FolderNotEmpty,
            _ => null
        };
}
