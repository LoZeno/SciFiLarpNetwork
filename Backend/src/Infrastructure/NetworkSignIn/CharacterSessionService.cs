using Marten;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

internal sealed class CharacterSessionService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : ICharacterSessionService
{
    /// <summary>Longer than any token the server issues; longer input is not hashed.</summary>
    private const int MaximumTokenLength = 128;

    public async Task<CharacterSession?> FindAsync(
        string? token,
        Guid deviceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > MaximumTokenLength)
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        var hash = SecretTokens.HashSecret(token);
        var session = await query.Query<CharacterSessionDocument>()
            .Where(document => document.TokenHash == hash)
            .FirstOrDefaultAsync(cancellationToken);
        if (session is null || session.DeviceId != deviceId || session.ExpiresAtUtc <= timeProvider.GetUtcNow() ||
            await query.LoadAsync<CharacterDocument>(session.CharacterId, cancellationToken) is not { } character)
        {
            return null;
        }

        return ToSession(session, character);
    }

    public async Task EndDeviceSessionsAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CharacterSessionDocument> deviceSessions;
        await using (var query = sessions.QuerySession())
        {
            deviceSessions = await query.Query<CharacterSessionDocument>()
                .Where(document => document.DeviceId == deviceId)
                .ToListAsync(cancellationToken);
        }

        foreach (var deviceSession in deviceSessions)
        {
            await EndAsync(deviceSession, cancellationToken);
        }
    }

    public static CharacterSession ToSession(CharacterSessionDocument session, CharacterDocument character) =>
        new(session.Id, character.Id, character.Title, character.Name, session.NetworkId, session.GameDay,
            session.ExpiresAtUtc);

    /// <summary>The end is attributed to the session's own character, the only actor the server knows for it.</summary>
    private async Task EndAsync(CharacterSessionDocument deviceSession, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(deviceSession.CharacterId.ToString("D"));
        var stream = await session.Events.FetchForWriting<CharacterSessionDocument>(deviceSession.Id, cancellationToken);
        if (stream.Aggregate is null)
        {
            return;
        }

        stream.AppendOne(new CharacterSessionEnded(deviceSession.Id, timeProvider.GetUtcNow()));

        // A concurrent end of the same session already achieved the same outcome.
        await session.TrySaveChangesAsync(cancellationToken);
    }
}
