using Marten;
using Microsoft.Extensions.Hosting;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// On start, rebuilds from their events the stored datapads with a removed folder or file that does not tell when it was
/// removed, as all did before SPEC-66, so administrators can see and restore it. Once every removal is told, this finds
/// nothing to do. A stored datapad whose events rebuild to no datapad is left as it is.
/// </summary>
public sealed class DatapadRemovalBackfill(IDocumentStore store) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        var stale = await session.Query<DatapadDocument>()
            .Where(datapad => datapad.Folders.Any(folder => folder.IsRemoved && folder.Removal == null)
                || datapad.Files.Any(file => file.IsRemoved && file.Removal == null))
            .Select(datapad => datapad.Id)
            .ToListAsync(cancellationToken);
        foreach (var datapadId in stale)
        {
            if (await session.Events.AggregateStreamAsync<DatapadDocument>(datapadId, token: cancellationToken) is { } rebuilt)
            {
                session.Store(rebuilt);
            }
        }

        await session.SaveChangesAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
