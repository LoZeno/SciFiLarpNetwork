using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

internal sealed class SubstanceIdentificationService(
    AttributedSessionFactory sessions,
    ScannedCards cards,
    ICharacterGameFlagService characterGameFlags) : ISubstanceIdentificationService
{
    public async Task<SubstanceIdentificationResult> IdentifyAsync(Guid characterId, string? code,
        CancellationToken cancellationToken = default)
    {
        var card = await cards.FindAsync(code, cancellationToken);
        if (card.Copy is not { Kind: CopySubjectKind.Substance } copy)
        {
            return Refused(card.IsKnown
                ? SubstanceIdentificationOutcome.NotASubstance
                : SubstanceIdentificationOutcome.CodeNotRecognized);
        }

        await using var query = sessions.QuerySession();
        var substance = await query.LoadAsync<SubstanceDocument>(copy.SubjectId, cancellationToken)
                        ?? throw new InvalidOperationException(
                            $"Copy {copy.CopyId} names the missing substance {copy.SubjectId}.");
        var gameFlags = await characterGameFlags.GetGameFlagsAsync(characterId, cancellationToken);
        if (!SubstanceIdentificationRoles.ReadableWith(gameFlags).Contains(substance.Role))
        {
            return Refused(SubstanceIdentificationOutcome.NotIdentifiable);
        }

        var type = await query.LoadAsync<SubstanceTypeDocument>(substance.SubstanceTypeId, cancellationToken)
                   ?? throw new InvalidOperationException(
                       $"Substance {substance.Id} names the missing substance type {substance.SubstanceTypeId}.");
        return new SubstanceIdentificationResult(SubstanceIdentificationOutcome.Succeeded, new IdentifiedSubstance(
            substance.Name, type.Name, substance.Role, substance.Description, substance.Effect, substance.UseMode,
            substance.Efficacy, substance.ExpiresOn, substance.ImageId, IsUsedUp: !copy.IsActive));
    }

    private static SubstanceIdentificationResult Refused(SubstanceIdentificationOutcome outcome) => new(outcome, null);
}
