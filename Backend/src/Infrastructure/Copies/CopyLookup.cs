using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>A QR code is a copy's stream identifier, and stream identifiers are unique, so one load finds any kind.</summary>
internal sealed class CopyLookup(AttributedSessionFactory sessions) : ICopyLookup
{
    public async Task<CopyReference?> FindAsync(string qrCode, CancellationToken cancellationToken = default)
    {
        if (CopyCodes.Parse(qrCode) is not { } copyId)
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        return await query.LoadAsync<CopyDocument>(copyId, cancellationToken) is { } copy
            ? new CopyReference(copy.Id, copy.Kind, copy.SubjectId, copy.IsActive)
            : null;
    }
}
