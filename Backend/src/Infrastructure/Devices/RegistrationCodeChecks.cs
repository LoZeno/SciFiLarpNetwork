using Marten;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

internal static class RegistrationCodeChecks
{
    /// <returns>Why <paramref name="code"/> can no longer be used or cancelled at <paramref name="now"/>, or
    /// <see langword="null"/> when it still can.</returns>
    public static DeviceOutcome? Refusal(RegistrationCodeDocument? code, DateTimeOffset now) =>
        code switch
        {
            null => DeviceOutcome.CodeUnknown,
            { State: not RegistrationCodeState.Unused } => DeviceOutcome.CodeUsed,
            _ when code.ExpiresAtUtc <= now => DeviceOutcome.CodeExpired,
            _ => null
        };

    extension(IQuerySession session)
    {
        /// <returns>The code that <paramref name="normalizedCode"/> belongs to, or <see langword="null"/>.</returns>
        public async Task<RegistrationCodeDocument?> FindRegistrationCodeAsync(
            string normalizedCode,
            CancellationToken cancellationToken)
        {
            var hash = SecretTokens.HashSecret(normalizedCode);
            var codeId = await session.Query<RegistrationCodeSecretDocument>()
                .Where(secret => secret.CodeHash == hash)
                .Select(secret => secret.Id)
                .FirstOrDefaultAsync(cancellationToken);
            return codeId == Guid.Empty ? null : await session.LoadAsync<RegistrationCodeDocument>(codeId, cancellationToken);
        }
    }
}
