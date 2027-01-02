using Marten;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

internal sealed class EventStoreSchema(IDocumentStore documentStore, EventStoreSettings settings) : IEventStoreSchema
{
    private static readonly SemaphoreSlim PreparationLock = new(1, 1);

    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        await PreparationLock.WaitAsync(cancellationToken);
        var hasConnected = false;
        try
        {
            await ConnectAsync(cancellationToken);
            hasConnected = true;
            await ApplyOrCheckAsync(cancellationToken);
        }
        // Npgsql and PostgreSQL report a stopped statement in several ways, some of them just like a time-out.
        catch (Exception exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("The start was stopped.", exception, cancellationToken);
        }
        catch (Exception exception) when (DatabaseStartErrors.Describe(exception, hasConnected) is { } described)
        {
            throw described;
        }
        finally
        {
            PreparationLock.Release();
        }
    }

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        await using var connection = documentStore.Storage.Database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
    }

    // Applying changes ignores AutoCreate.None, so the mode is decided here and not left to Marten.
    private Task ApplyOrCheckAsync(CancellationToken cancellationToken) =>
        settings.SchemaChanges == SchemaChanges.Automatic
            ? documentStore.Storage.ApplyAllConfiguredChangesToDatabaseAsync()
            : documentStore.Storage.Database.AssertDatabaseMatchesConfigurationAsync(cancellationToken);
}
