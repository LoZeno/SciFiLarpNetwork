using Marten;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards;

internal sealed class AccessCodeService(AttributedSessionFactory sessions) : IAccessCodeService
{
    public async Task<AccessCodeHolder?> FindAsync(
        string code,
        DateOnly gameDay,
        CancellationToken cancellationToken = default)
    {
        if (AccessCodeText.Text.Normalize(code) is not { } normalizedCode)
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        var hash = SecretTokens.HashSecret(normalizedCode);
        var streamId = await query.Query<AccessCodeSecretDocument>()
            .Where(secret => secret.CodeHash == hash)
            .Select(secret => secret.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (streamId == Guid.Empty ||
            await query.LoadAsync<AccessCodeDocument>(streamId, cancellationToken) is not { } accessCode ||
            await query.LoadAsync<LarpEventDocument>(accessCode.EventId, cancellationToken) is not { } larpEvent ||
            larpEvent.Days.All(day => day.Date != gameDay))
        {
            return null;
        }

        return new AccessCodeHolder(accessCode.CharacterId, accessCode.EventId,
            new PrintedAccessCard(accessCode.Id, accessCode.Version));
    }
}
