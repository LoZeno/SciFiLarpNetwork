using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>Turns substance documents into what players may know of them.</summary>
internal static class PlayerSubstances
{
    extension(IQuerySession session)
    {
        /// <param name="isUsedUp">Whether the card the player holds is deactivated.</param>
        public async Task<IdentifiedSubstance> DescribeForPlayersAsync(SubstanceDocument substance, bool isUsedUp,
            CancellationToken cancellationToken)
        {
            var type = await session.LoadAsync<SubstanceTypeDocument>(substance.SubstanceTypeId, cancellationToken)
                       ?? throw new InvalidOperationException(
                           $"Substance {substance.Id} names the missing substance type {substance.SubstanceTypeId}.");
            return new IdentifiedSubstance(
                substance.Name, type.Name, substance.Role, substance.Description, substance.Effect, substance.UseMode,
                substance.Efficacy, substance.ExpiresOn, substance.ImageId, isUsedUp);
        }
    }
}
