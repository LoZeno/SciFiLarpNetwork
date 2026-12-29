using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class BreachDatapadService(AttributedSessionFactory sessions, DatapadCodes codes, TimeProvider timeProvider)
    : IBreachDatapadService
{
    public async Task<BreachDatapad?> FindChosenAsync(OpenBreach breach, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.FindOpenBreachAsync(breach, cancellationToken) is { CopyDatapad: { } key }
               && await session.LoadAsync<DatapadDocument>(key.DatapadId, cancellationToken) is { } datapad
            ? new BreachDatapad(datapad.Name)
            : null;
    }

    public async Task<DatapadReaderResult<BreachDatapad>> ChooseAsync(OpenBreach breach, string? code,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var found = await codes.FindAsync(query, breach.CharacterId, code, cancellationToken);
        if (found.Value is not var (datapad, key))
        {
            return new DatapadReaderResult<BreachDatapad>(found.Outcome, null, found.RetryAfter);
        }

        return await LostRaces.RetriedAsync(() => TryRememberAsync(breach, key, cancellationToken))
            ? new DatapadReaderResult<BreachDatapad>(DatapadReaderOutcome.Succeeded, new BreachDatapad(datapad.Name))
            : new DatapadReaderResult<BreachDatapad>(DatapadReaderOutcome.BreachEnded, null);
    }

    private async Task<bool> TryRememberAsync(OpenBreach breach, DatapadKey key, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        var stream = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(breach.CharacterId, breach.NetworkId), cancellationToken);
        if (!stream.Aggregate.IsStillOpen(breach))
        {
            return false;
        }

        stream.AppendOne(new BreachDatapadChosen(breach.BreachId, key.DatapadId, key.AccessCode, key.CopyId,
            timeProvider.GetUtcNow()));
        await session.SaveChangesAsync(cancellationToken);
        return true;
    }
}
