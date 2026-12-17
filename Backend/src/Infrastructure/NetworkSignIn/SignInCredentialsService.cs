using JasperFx;
using Marten;
using Marten.Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

internal sealed partial class SignInCredentialsService(
    AttributedSessionFactory sessions,
    IAccessCodeService accessCodes,
    ICharacterSessionService characterSessions,
    INetworkSignInService signIn,
    IGameDayClock gameDayClock,
    IPasswordHasher<object> passwordHasher,
    TimeProvider timeProvider,
    ILogger<SignInCredentialsService> logger) : ISignInCredentialsService
{
    private readonly object passwordSubject = new();

    public async Task<SignInCredentialsResult> CreateAsync(
        Guid deviceId,
        Guid networkId,
        NewSignInCredentials credentials,
        CancellationToken cancellationToken = default)
    {
        await characterSessions.EndDeviceSessionsAsync(deviceId, CharacterSessionEndReason.SignInAttempt, cancellationToken);
        var outcome = await SaveAsync(credentials, cancellationToken);
        return outcome == SignInCredentialsOutcome.Saved
            ? new SignInCredentialsResult(outcome, await signIn.SignInWithPasswordAsync(
                deviceId, networkId, credentials.UserName, credentials.Password, cancellationToken))
            : SignInCredentialsResult.Failure(outcome);
    }

    private async Task<SignInCredentialsOutcome> SaveAsync(
        NewSignInCredentials credentials,
        CancellationToken cancellationToken)
    {
        if (!SignInCredentialRules.IsValidUserName(credentials.UserName))
        {
            return SignInCredentialsOutcome.InvalidUserName;
        }

        if (!SignInCredentialRules.IsValidPassword(credentials.Password))
        {
            return SignInCredentialsOutcome.InvalidPassword;
        }

        // The code is checked before the username, so only the holder of a valid card learns which names are taken.
        if (await accessCodes.FindAsync(credentials.AccessCode, gameDayClock.Current().Date, cancellationToken)
            is not { } holder)
        {
            return SignInCredentialsOutcome.AccessCodeNotRecognised;
        }

        // The page is anonymous at the HTTP level; the change is attributed to the character the code was checked for.
        await using var session = sessions.OpenSession(holder.CharacterId.ToString("D"));
        var character = await session.Events.FetchForWriting<CharacterDocument>(holder.CharacterId, cancellationToken);
        if (character.Aggregate is null)
        {
            return SignInCredentialsOutcome.AccessCodeNotRecognised;
        }

        // Printing the card again before the commit voids the code, so the commit must fail.
        var card = await session.Events.FetchForWriting<AccessCodeDocument>(holder.Card.AccessCodeId, cancellationToken);
        card.AlwaysEnforceConsistency = true;
        if (card.Aggregate?.Version != holder.Card.Version)
        {
            return SignInCredentialsOutcome.ConcurrentChange;
        }

        var normalizedUserName = SignInCredentialRules.NormalizeUserName(credentials.UserName);
        if (await session.Query<CharacterPasswordDocument>()
                .Where(secret => secret.NormalizedUserName == normalizedUserName && secret.Id != holder.CharacterId)
                .AnyAsync(cancellationToken))
        {
            return SignInCredentialsOutcome.UserNameAlreadyUsed;
        }

        var credentialsId = Guid.NewGuid();
        character.AppendOne(new CharacterCredentialsCreated(
            holder.CharacterId, credentialsId, credentials.UserName.Trim(), timeProvider.GetUtcNow()));
        session.Store(new CharacterPasswordDocument(holder.CharacterId, credentialsId, normalizedUserName,
            passwordHasher.HashPassword(passwordSubject, credentials.Password)));
        return await CommitAsync(session, holder.CharacterId, cancellationToken);
    }

    private async Task<SignInCredentialsOutcome> CommitAsync(
        IDocumentSession session,
        Guid characterId,
        CancellationToken cancellationToken)
    {
        try
        {
            return await session.TrySaveChangesAsync(cancellationToken)
                ? SignInCredentialsOutcome.Saved
                : SignInCredentialsOutcome.ConcurrentChange;
        }
        catch (DocumentAlreadyExistsException)
        {
            // The unique index on NormalizedUserName rejects a command that claimed the name after the query above.
            return SignInCredentialsOutcome.UserNameAlreadyUsed;
        }
        catch (Exception exception) when (exception is NpgsqlException or MartenCommandException)
        {
            var sqlState = (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState;
            LogNotSaved(exception, characterId, exception.GetType().Name, sqlState ?? "none");
            return SignInCredentialsOutcome.NotSaved;
        }
    }

    /// <summary>The exception holds the failed SQL without its parameters, so no verifier reaches the log.</summary>
    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Sign-in credentials of character {CharacterId} were not saved: {Failure} (SQL state {SqlState}).")]
    private partial void LogNotSaved(Exception exception, Guid characterId, string failure, string sqlState);
}
