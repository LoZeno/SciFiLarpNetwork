using Marten;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

/// <summary>Checks on every request that what a session was opened with still holds.</summary>
internal static class SignInBases
{
    extension(IQuerySession query)
    {
        /// <param name="character">The session's character, or <see langword="null"/> when there is none any more.</param>
        /// <returns><see langword="null"/> while the card or the credentials are still the current ones and the sign-in
        /// rules still let the character in.</returns>
        public async Task<SignInLoss?> FindSignInLossAsync(SignInBasis basis, CharacterDocument? character,
            CancellationToken cancellationToken)
        {
            if (character is null)
            {
                return new SignInLoss(SignInLossKind.Refused, SignInRefusal.NotRecognised);
            }

            if (basis.AccessCodeId is { } accessCodeId)
            {
                var card = await query.LoadAsync<AccessCodeDocument>(accessCodeId, cancellationToken);
                if (card?.Version != basis.AccessCodeVersion)
                {
                    return new SignInLoss(SignInLossKind.CardPrintedAgain);
                }
            }
            else if (character.Credentials?.CredentialsId != basis.CredentialsId)
            {
                return new SignInLoss(SignInLossKind.CredentialsChanged);
            }

            var candidate = await SignInCandidates.LoadAsync(query, character, basis.EventId, basis.GameDay, cancellationToken);
            return NetworkSignInRules.Check(candidate, basis.NetworkId) is { } refusal
                ? new SignInLoss(SignInLossKind.Refused, refusal)
                : null;
        }
    }
}
