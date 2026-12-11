using Marten;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Domain.Events.RegistrationCodeEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

/// <summary>
/// Each code is its own event stream. Its hash is a plain document written in the same transaction as the code's first
/// event. Using and cancelling a code go through <c>FetchForWriting</c> on that stream, so of two commands racing for
/// one code only the first commits.
/// </summary>
internal sealed class RegistrationCodeService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : IRegistrationCodeService
{
    public async Task<RegistrationCodeIssueResult> IssueAsync(
        IReadOnlyList<Guid> networkIds,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var networkCheck = await session.CheckSelectedNetworksAsync(networkIds, cancellationToken);
        if (networkCheck != DeviceOutcome.Succeeded)
        {
            return new RegistrationCodeIssueResult(networkCheck, null);
        }

        var code = await CreateUnusedCodeTextAsync(session, cancellationToken);
        var codeId = Guid.NewGuid();
        var now = timeProvider.GetUtcNow();
        var expiresAtUtc = now + RegistrationCodeRules.Lifetime;
        session.Events.StartStream<RegistrationCodeDocument>(
            codeId,
            new RegistrationCodeIssued(codeId, [.. networkIds], expiresAtUtc, now));
        session.Store(new RegistrationCodeSecretDocument(codeId, SecretTokens.HashSecret(code)));
        await session.SaveChangesAsync(cancellationToken);

        return new RegistrationCodeIssueResult(
            DeviceOutcome.Succeeded,
            new RegistrationCodeIssue(codeId, GroupedCodeText.Format(code), [.. networkIds], expiresAtUtc));
    }

    public async Task<IReadOnlyList<RegistrationCodeSummary>> GetUnusedCodesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var now = timeProvider.GetUtcNow();
        var codes = await query.Query<RegistrationCodeDocument>()
            .Where(code => code.State == RegistrationCodeState.Unused && code.ExpiresAtUtc > now)
            .OrderBy(code => code.ExpiresAtUtc)
            .ToListAsync(cancellationToken);
        var names = await AdministratorNames.LoadAsync(query, codes.Select(code => code.IssuedBy), cancellationToken);
        return
        [
            .. codes.Select(code => new RegistrationCodeSummary(
                code.Id,
                code.NetworkIds,
                names.Describe(code.IssuedBy),
                code.IssuedAtUtc,
                code.ExpiresAtUtc))
        ];
    }

    public async Task<DeviceOutcome> CancelAsync(Guid codeId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<RegistrationCodeDocument>(codeId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (RegistrationCodeChecks.Refusal(stream.Aggregate, now) is { } refusal)
        {
            return refusal;
        }

        stream.AppendOne(new RegistrationCodeCancelled(codeId, now));

        // Only a use or another cancel of the same code can win the race; either way the code is gone.
        return await session.TrySaveChangesAsync(cancellationToken) ? DeviceOutcome.Succeeded : DeviceOutcome.CodeUsed;
    }

    /// <summary>
    /// Codes are drawn from about 850 billion values, so a clash with a stored hash is unlikely but checked; the unique
    /// index on the hash still refuses a clash committed at the same moment.
    /// </summary>
    private static async Task<string> CreateUnusedCodeTextAsync(IQuerySession session, CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = RegistrationCodeText.Text.Create();
            var hash = SecretTokens.HashSecret(code);
            if (!await session.Query<RegistrationCodeSecretDocument>().AnyAsync(secret => secret.CodeHash == hash,
                    cancellationToken))
            {
                return code;
            }
        }
    }
}
