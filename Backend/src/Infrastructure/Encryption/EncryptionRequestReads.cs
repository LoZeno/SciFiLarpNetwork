using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Encryption;

internal static class EncryptionRequestReads
{
    extension(EncryptionRequestDocument request)
    {
        public EncryptionRequestState StateAt(DateTimeOffset now) =>
            request.State is EncryptionRequestState.Open or EncryptionRequestState.Approved && request.ExpiresAtUtc <= now
                ? EncryptionRequestState.Expired
                : request.State;

        /// <summary>Whether there is more to protect now than the helper who approved it played for.</summary>
        public bool IsOutgrownBy(EncryptionScope scope, int level) =>
            request.HelperCharacterId is not { } helperId
            || !request.Openings.TryGetValue(helperId, out var opening)
            || opening.Game.IsOutgrownBy(scope, level);
    }

    extension(IDocumentSession session)
    {
        /// <summary>
        /// The approved request an owner confirms with, locked to its version, so of two confirmations only one commits.
        /// Append <c>EncryptionRequestUsed</c> to it in the commit that encrypts.
        /// </summary>
        /// <param name="isForItem">Whether the request is for the folder, file or inbox being encrypted.</param>
        /// <returns>
        /// <see langword="null"/> when the request is not approved now, or belongs to another session, network or item.
        /// </returns>
        public async Task<IEventStream<EncryptionRequestDocument>?> FetchApprovedAsync(
            EncryptionProof proof,
            Guid ownerCharacterId,
            Guid networkId,
            Func<EncryptionRequestDocument, bool> isForItem,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            if (await session.LoadAsync<EncryptionRequestDocument>(proof.EncryptionRequestId, cancellationToken) is null)
            {
                return null;
            }

            var stream = await session.Events.FetchForWriting<EncryptionRequestDocument>(
                proof.EncryptionRequestId, cancellationToken);
            return stream.Aggregate is { } request
                && request.OwnerCharacterId == ownerCharacterId
                && request.NetworkId == networkId
                && request.OwnerSessionId == proof.OwnerSessionId
                && request.StateAt(now) == EncryptionRequestState.Approved
                && isForItem(request)
                    ? stream
                    : null;
        }
    }
}
