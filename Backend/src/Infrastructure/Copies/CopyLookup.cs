using Marten;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>Both codes come from a copy's stream identifier, and stream identifiers are unique, so one query finds any kind.</summary>
internal sealed class CopyLookup(AttributedSessionFactory sessions) : ICopyLookup
{
    public async Task<CopyReference?> FindAsync(string qrCode, CancellationToken cancellationToken = default)
    {
        if (CopyCodes.Parse(qrCode) is not { } copyId)
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        return Reference(await query.LoadAsync<CopyDocument>(copyId, cancellationToken));
    }

    public async Task<CopyReference?> FindByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (CopyCodes.ParsePrintedCode(code) is not var (first, last))
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        return Reference(await query.Query<CopyDocument>()
            .Where(copy => copy.Id.CompareTo(first) >= 0 && copy.Id.CompareTo(last) <= 0)
            .FirstOrDefaultAsync(cancellationToken));
    }

    private static CopyReference? Reference(CopyDocument? copy) =>
        copy is null ? null : new CopyReference(copy.Id, copy.Kind, copy.SubjectId, copy.IsActive);
}
