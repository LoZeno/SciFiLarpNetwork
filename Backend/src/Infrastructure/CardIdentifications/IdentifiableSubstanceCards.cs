using Marten;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.CardIdentifications;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications;

/// <summary>Substance cards, of which a character identifies the roles its skills let it read (WEBFORM-20, WEBFORM-21).</summary>
internal sealed class IdentifiableSubstanceCards(ICharacterGameFlagService characterGameFlags) : IIdentifiableCards
{
    public CopySubjectKind Kind => CopySubjectKind.Substance;

    /// <summary>One wait for every role: another one for toxins would tell what the card is before the result.</summary>
    public int WaitSeconds(WaitTimes waitTimes) => waitTimes.SubstanceIdentificationSeconds;

    public async Task<IdentifiedCard?> ReadAsync(IQuerySession session, CopyReference copy, Guid characterId,
        CancellationToken cancellationToken)
    {
        var substance = await session.LoadAsync<SubstanceDocument>(copy.SubjectId, cancellationToken)
                        ?? throw new InvalidOperationException(
                            $"Copy {copy.CopyId} names the missing substance {copy.SubjectId}.");
        var gameFlags = await characterGameFlags.GetGameFlagsAsync(characterId, cancellationToken);
        return SubstanceIdentificationRoles.ReadableWith(gameFlags).Contains(substance.Role)
            ? new IdentifiedCard(
                Substance: await session.DescribeForPlayersAsync(substance, isUsedUp: !copy.IsActive, cancellationToken))
            : null;
    }
}
