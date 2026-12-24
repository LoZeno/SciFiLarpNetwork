using JasperFx;
using JasperFx.Events;
using Marten;
using Marten.Exceptions;
using Microsoft.Extensions.Logging;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings;

/// <summary>
/// Saves follow Marten's command handler workflow: <c>FetchForWriting</c> with the client's expected version, then one
/// commit. Each section has its own stream, so sections never conflict with each other.
/// </summary>
internal sealed partial class GameSettingsService<TValues, TDocument>(
    AttributedSessionFactory sessions,
    TimeProvider timeProvider,
    GameSettingsStream<TValues, TDocument> stream,
    ILogger<GameSettingsService<TValues, TDocument>> logger) : IGameSettingsService<TValues>
    where TValues : class
    where TDocument : class
{
    public async Task<GameSettingsSection<TValues>> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<TDocument>(stream.StreamId, cancellationToken) is { } document
            ? stream.ToSection(document)
            : new GameSettingsSection<TValues>(stream.Defaults, 0);
    }

    public async Task<GameSettingsResult<TValues>> SaveAsync(
        long expectedVersion,
        TValues values,
        CancellationToken cancellationToken = default)
    {
        var check = stream.Check(values);
        if (check != GameSettingsOutcome.Succeeded)
        {
            return Failure(check);
        }

        await using var session = sessions.OpenSession();
        try
        {
            var current = await session.Events.FetchForWriting<TDocument>(stream.StreamId, expectedVersion, cancellationToken);
            current.AppendOne(stream.ToEvent(values, timeProvider.GetUtcNow()));
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is ConcurrencyException or ExistingStreamIdCollisionException)
        {
            return Failure(GameSettingsOutcome.StaleVersion);
        }
        catch (Exception exception) when (exception is NpgsqlException or MartenCommandException)
        {
            var sqlState = (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState;
            LogNotSaved(exception, typeof(TValues).Name, stream.StreamId, exception.GetType().Name, sqlState ?? "none");
            return Failure(GameSettingsOutcome.PersistenceFailed);
        }

        // The save's own values and version, not a read-back: another save may already have followed.
        return new GameSettingsResult<TValues>(GameSettingsOutcome.Succeeded,
            new GameSettingsSection<TValues>(values, expectedVersion + 1));
    }

    private static GameSettingsResult<TValues> Failure(GameSettingsOutcome outcome) => new(outcome, null);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Game settings {Section} (stream {StreamId}) were not saved: {Failure} (SQL state {SqlState}).")]
    private partial void LogNotSaved(Exception exception, string section, Guid streamId, string failure, string sqlState);
}
