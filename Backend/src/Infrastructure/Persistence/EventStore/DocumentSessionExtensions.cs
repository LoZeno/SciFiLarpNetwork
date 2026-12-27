using JasperFx;
using JasperFx.Events;
using Marten;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

internal static class DocumentSessionExtensions
{
    extension(IDocumentSession session)
    {
        /// <summary>
        /// Commits the session and reports <see langword="false"/> when Marten rejects it with a
        /// <see cref="ConcurrencyException"/>; in that case nothing was written.
        /// </summary>
        public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
        {
            try
            {
                await session.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (ConcurrencyException)
            {
                return false;
            }
        }

        /// <summary>
        /// Like <see cref="TrySaveChangesAsync"/>, for a session that may also start a stream or save a client request id:
        /// <see langword="false"/> when another command started the stream or another copy of the request was saved first.
        /// </summary>
        public async Task<bool> TrySaveFirstAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await session.TrySaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is ExistingStreamIdCollisionException or DocumentAlreadyExistsException)
            {
                return false;
            }
        }
    }
}
