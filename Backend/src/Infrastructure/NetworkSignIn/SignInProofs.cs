using Microsoft.AspNetCore.Identity;
using Marten;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

/// <summary>
/// Checks what somebody shows to say who they are, for the sign-in screen (SPEC-43, SPEC-45) and the hacking access
/// (SPEC-68).
/// </summary>
internal sealed class SignInProofs(
    AttributedSessionFactory sessions,
    IAccessCodeService accessCodes,
    IPasswordHasher<object> passwordHasher)
{
    private readonly object passwordSubject = new();

    /// <summary>
    /// Checked when nobody has the username, so that the time an answer takes does not tell which usernames exist.
    /// </summary>
    private readonly string unknownUserPasswordHash =
        passwordHasher.HashPassword(new object(), SecretTokens.CreateRandomToken());

    /// <returns><see langword="null"/> when the code is nobody's on this game day.</returns>
    public async Task<SignInProof?> CheckAccessCodeAsync(string accessCode, DateOnly gameDay,
        CancellationToken cancellationToken) =>
        await accessCodes.FindAsync(accessCode, gameDay, cancellationToken) is { } holder
            ? new SignInProof(holder.CharacterId, holder.EventId, holder.Card, CredentialsId: null)
            : null;

    /// <returns><see langword="null"/> when the username is unknown or the password is wrong.</returns>
    public async Task<SignInProof?> CheckPasswordAsync(string userName, string password, DateOnly gameDay,
        CancellationToken cancellationToken)
    {
        if (!SignInCredentialRules.IsValidUserName(userName) || !SignInCredentialRules.IsValidPassword(password))
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        var normalizedUserName = SignInCredentialRules.NormalizeUserName(userName);
        var secret = await query.Query<CharacterPasswordDocument>()
            .Where(document => document.NormalizedUserName == normalizedUserName)
            .FirstOrDefaultAsync(cancellationToken);
        var verification = passwordHasher.VerifyHashedPassword(
            passwordSubject, secret?.PasswordHash ?? unknownUserPasswordHash, password);
        if (secret is null || verification == PasswordVerificationResult.Failed)
        {
            return null;
        }

        var eventId = await SignInCandidates.FindRegisteredEventIdAsync(query, secret.Id, gameDay, cancellationToken);
        return new SignInProof(secret.Id, eventId, Card: null, secret.CredentialsId);
    }

    /// <param name="networkId">The network the character must have; <see langword="null"/> when it needs none.</param>
    /// <returns>The character, or the first sign-in rule that refuses it.</returns>
    public async Task<(CharacterDocument? Character, SignInRefusal? Refusal)> FindCharacterAsync(SignInProof? proof,
        Guid? networkId, DateOnly gameDay, CancellationToken cancellationToken)
    {
        if (proof is null)
        {
            return (null, SignInRefusal.NotRecognised);
        }

        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<CharacterDocument>(proof.CharacterId, cancellationToken) is not { } character)
        {
            return (null, SignInRefusal.NotRecognised);
        }

        var candidate = await SignInCandidates.LoadAsync(query, character, proof.EventId, gameDay, cancellationToken);
        return (character, NetworkSignInRules.Check(candidate, networkId));
    }
}
