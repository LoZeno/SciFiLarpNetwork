using Marten;
using Marten.Services;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>
/// Runs an action once, just before the next database command that names a given table, so a test can change the data in
/// the moment between two reads of one command (Marten's <see cref="IMartenSessionLogger.OnBeforeExecute(NpgsqlCommand)"/>).
/// It also counts such commands, so a test can check that more data does not take more round trips.
/// </summary>
public sealed class NextReadHook : IMartenLogger, IMartenSessionLogger
{
    private (string Table, Func<Task> Act)? _armed;

    private string? _countedTable;

    private int _count;

    /// <typeparam name="T">The document type whose table the counted commands name.</typeparam>
    /// <returns>How many commands named the table while <paramref name="act"/> ran.</returns>
    public async Task<int> CountOfAsync<T>(IDocumentStore store, Func<Task> act)
    {
        _count = 0;
        _countedTable = store.Options.FindOrResolveDocumentType(typeof(T)).TableName.Name;
        try
        {
            await act();
            return Volatile.Read(ref _count);
        }
        finally
        {
            _countedTable = null;
        }
    }

    /// <typeparam name="T">The document type whose table the command reads.</typeparam>
    public void ArmBeforeReadOf<T>(IDocumentStore store, Func<Task> act) =>
        _armed = (store.Options.FindOrResolveDocumentType(typeof(T)).TableName.Name, act);

    /// <summary>Drops an action that never ran, so it cannot fire in a later test.</summary>
    public void Disarm() => _armed = null;

    public IMartenSessionLogger StartSession(IQuerySession session) => this;

    public void OnBeforeExecute(NpgsqlCommand command) => RunBefore(command.CommandText);

    public void OnBeforeExecute(NpgsqlBatch batch) =>
        RunBefore(string.Join('\n', batch.BatchCommands.Cast<NpgsqlBatchCommand>().Select(command => command.CommandText)));

    public void SchemaChange(string sql)
    {
    }

    public void LogSuccess(NpgsqlCommand command)
    {
    }

    public void LogFailure(NpgsqlCommand command, Exception ex)
    {
    }

    public void LogSuccess(NpgsqlBatch batch)
    {
    }

    public void LogFailure(NpgsqlBatch batch, Exception ex)
    {
    }

    public void LogFailure(Exception ex, string message)
    {
    }

    public void RecordSavedChanges(IDocumentSession session, IChangeSet commit)
    {
    }

    private void RunBefore(string sql)
    {
        if (_countedTable is { } counted && sql.Contains(counted, StringComparison.Ordinal))
        {
            Interlocked.Increment(ref _count);
        }

        if (_armed is { } armed && sql.Contains(armed.Table, StringComparison.Ordinal))
        {
            _armed = null;
            Task.Run(armed.Act).GetAwaiter().GetResult();
        }
    }
}
