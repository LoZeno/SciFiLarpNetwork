using Marten;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Domain.CardIdentifications;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications;

/// <summary>What sets one kind of identifiable card apart from the others.</summary>
internal interface IIdentifiableCards
{
    CopySubjectKind Kind { get; }

    int WaitSeconds(WaitTimes waitTimes);

    /// <returns>What is on the card now, or <see langword="null"/> when the character cannot identify it.</returns>
    Task<IdentifiedCard?> ReadAsync(IQuerySession session, CopyReference copy, Guid characterId,
        CancellationToken cancellationToken);
}
