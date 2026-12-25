using Marten;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>
/// Tells what card a player scanned, or whose printed code they typed. The code of a network access card is a secret, so it counts as unknown.
/// </summary>
internal sealed class ScannedCards(AttributedSessionFactory sessions, ICopyLookup copies)
{
    private static readonly ScannedCard Unknown = new(null, IsKnown: false);

    /// <param name="code">The scanned or typed text; text that is neither a QR code nor a printed code is unknown.</param>
    public async Task<ScannedCard> FindAsync(string? code, CancellationToken cancellationToken)
    {
        if (CopyQrCodes.Normalize(code) is not { } qrCode)
        {
            return code is not null && await copies.FindByCodeAsync(code, cancellationToken) is { } typed
                ? new ScannedCard(typed, IsKnown: true)
                : Unknown;
        }

        if (await copies.FindAsync(qrCode, cancellationToken) is { } copy)
        {
            return new ScannedCard(copy, IsKnown: true);
        }

        await using var query = sessions.QuerySession();
        return await query.Query<CharacterDocument>().AnyAsync(character => character.QrIdentifier == qrCode, cancellationToken)
            ? new ScannedCard(null, IsKnown: true)
            : Unknown;
    }
}
