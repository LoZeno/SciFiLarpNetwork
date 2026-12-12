using JasperFx;
using JasperFx.Events;
using Marten;
using Marten.Exceptions;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.Events.DeviceEvents;
using SciFiLarpNetwork.Backend.Domain.Events.RegistrationCodeEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

/// <summary>
/// Device commands follow Marten's command handler workflow: <c>FetchForWriting</c> on the device stream, then one
/// <c>SaveChangesAsync</c>. The secret hash is a plain document written and deleted in the same transaction as the
/// device's events. A network disabled while a command runs is still refused when the device opens it, so commands do
/// not lock the network streams.
/// </summary>
internal sealed class DeviceRegistrationService(
    AttributedSessionFactory sessions,
    ICharacterSessionService characterSessions,
    TimeProvider timeProvider) : IDeviceRegistrationService
{
    public async Task<DeviceRegistrationResult> RegisterAsync(
        string code,
        string name,
        CancellationToken cancellationToken = default)
    {
        if (!CatalogNames.IsValid(name))
        {
            return Failure(DeviceOutcome.InvalidName);
        }

        if (RegistrationCodeText.Text.Normalize(code) is not { } normalizedCode)
        {
            return Failure(DeviceOutcome.CodeUnknown);
        }

        RegistrationCodeDocument? issued;
        await using (var query = sessions.QuerySession())
        {
            issued = await query.FindRegistrationCodeAsync(normalizedCode, cancellationToken);
        }

        if (RegistrationCodeChecks.Refusal(issued, timeProvider.GetUtcNow()) is { } refusal)
        {
            return Failure(refusal);
        }

        // The server has just established the actor from the code: the registration is the issuing administrator's.
        await using var session = sessions.OpenSession(issued!.IssuedBy);
        return await RegisterWithCodeAsync(session, issued, name, cancellationToken);
    }

    private async Task<DeviceRegistrationResult> RegisterWithCodeAsync(
        IDocumentSession session,
        RegistrationCodeDocument issued,
        string name,
        CancellationToken cancellationToken)
    {
        IEventStream<RegistrationCodeDocument> codeStream;
        try
        {
            codeStream = await session.Events.FetchForWriting<RegistrationCodeDocument>(issued.Id, issued.Version,
                cancellationToken);
        }
        catch (ConcurrencyException)
        {
            return Failure(DeviceOutcome.CodeUsed);
        }

        var networkIds = await session.LoadEnabledNetworkIdsAsync(issued.NetworkIds, cancellationToken);
        if (networkIds.Count == 0)
        {
            return Failure(DeviceOutcome.CodeNetworksUnavailable);
        }

        var normalizedName = CatalogNames.Normalize(name);
        if (await session.Query<DeviceDocument>().AnyAsync(device => device.NormalizedName == normalizedName,
                cancellationToken))
        {
            return Failure(DeviceOutcome.NameAlreadyUsed);
        }

        var deviceId = Guid.NewGuid();
        var secret = SecretTokens.CreateRandomToken();
        var now = timeProvider.GetUtcNow();
        codeStream.AppendOne(new RegistrationCodeUsed(issued.Id, deviceId, now));
        session.Events.StartStream<DeviceDocument>(
            deviceId,
            new DeviceRegistered(deviceId, name.Trim(), normalizedName, [.. networkIds], now));
        session.Store(new DeviceSecretDocument(deviceId, SecretTokens.HashSecret(secret)));
        try
        {
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyException)
        {
            // Another device used or an administrator cancelled the code first; nothing was written.
            return Failure(DeviceOutcome.CodeUsed);
        }
        catch (DocumentAlreadyExistsException)
        {
            // A concurrent registration claimed the same name first.
            return Failure(DeviceOutcome.NameAlreadyUsed);
        }

        var saved = await session.LoadAsync<DeviceDocument>(deviceId, cancellationToken);
        return new DeviceRegistrationResult(DeviceOutcome.Succeeded, new DeviceRegistration(saved!.ToSummary(), secret));
    }

    public async Task<DeviceResult> ChangeNetworksAsync(
        Guid deviceId,
        long expectedVersion,
        IReadOnlyList<Guid> networkIds,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var networkCheck = await session.CheckSelectedNetworksAsync(networkIds, cancellationToken);
        if (networkCheck != DeviceOutcome.Succeeded)
        {
            return new DeviceResult(networkCheck, null);
        }

        IEventStream<DeviceDocument> stream;
        try
        {
            stream = await session.Events.FetchForWriting<DeviceDocument>(deviceId, expectedVersion, cancellationToken);
        }
        catch (ConcurrencyException)
        {
            return await LostOutcomeAsync(deviceId, cancellationToken);
        }

        if (stream.Aggregate is not { } current)
        {
            return new DeviceResult(DeviceOutcome.NotFound, null);
        }

        var keptDisabled = await session.LoadDisabledNetworkIdsAsync(current.NetworkIds, cancellationToken);
        Guid[] updated = [.. networkIds, .. keptDisabled.Except(networkIds)];
        if (updated.ToHashSet().SetEquals(current.NetworkIds))
        {
            return new DeviceResult(DeviceOutcome.Succeeded, current.ToSummary());
        }

        stream.AppendOne(new DeviceNetworksChanged(deviceId, updated, timeProvider.GetUtcNow()));
        if (!await session.TrySaveChangesAsync(cancellationToken))
        {
            return await LostOutcomeAsync(deviceId, cancellationToken);
        }

        var saved = await session.LoadAsync<DeviceDocument>(deviceId, cancellationToken);
        return new DeviceResult(DeviceOutcome.Succeeded, saved!.ToSummary());
    }

    public async Task<DeviceOutcome> UnregisterAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DeviceDocument>(deviceId, cancellationToken);
        if (stream.Aggregate is null)
        {
            return DeviceOutcome.NotFound;
        }

        stream.AppendOne(new DeviceUnregistered(deviceId, timeProvider.GetUtcNow()));
        session.Delete<DeviceSecretDocument>(deviceId);

        // A concurrent unregister or change of the same device won; either way the device is gone or must be retried.
        if (!await session.TrySaveChangesAsync(cancellationToken))
        {
            return (await LostOutcomeAsync(deviceId, cancellationToken)).Outcome;
        }

        // Nothing finds a session of an unregistered device again, so it is ended now.
        await characterSessions.EndDeviceSessionsAsync(deviceId, CharacterSessionEndReason.DeviceUnregistered,
            cancellationToken);
        return DeviceOutcome.Succeeded;
    }

    private async Task<DeviceResult> LostOutcomeAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return new DeviceResult(
            await query.LoadAsync<DeviceDocument>(deviceId, cancellationToken) is null
                ? DeviceOutcome.NotFound
                : DeviceOutcome.StaleVersion,
            null);
    }

    private static DeviceRegistrationResult Failure(DeviceOutcome outcome) => new(outcome, null);
}
