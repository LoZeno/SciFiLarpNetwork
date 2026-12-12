using Marten;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Players;
using SciFiLarpNetwork.Backend.Infrastructure.LarpEvents.LarpEventDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

/// <summary>Reads what the sign-in rules need about a character, at sign-in and again on every session check.</summary>
internal static class SignInCandidates
{
    public static async Task<SignInCandidate> LoadAsync(
        IQuerySession query,
        CharacterDocument character,
        Guid eventId,
        DateOnly gameDay,
        CancellationToken cancellationToken)
    {
        var player = await query.LoadAsync<PlayerDocument>(character.PlayerId, cancellationToken);
        var larpEvent = await query.LoadAsync<LarpEventDocument>(eventId, cancellationToken);
        var defaultNetworkId = await query.LoadDefaultNetworkIdAsync(cancellationToken);
        var networks = new CharacterNetworkSet(character.NetworkIds, character.HasDefaultNetwork).Held(defaultNetworkId);
        return new SignInCandidate(
            character is { Status: CharacterStatus.Active, IsArchived: false },
            player is { Status: PlayerStatus.Active, IsArchived: false },
            larpEvent is not null && IsRegisteredFor(larpEvent, character.Id, gameDay),
            networks);
    }

    private static bool IsRegisteredFor(LarpEventDocument larpEvent, Guid characterId, DateOnly gameDay)
    {
        var dayIds = larpEvent.Days.Where(day => day.Date == gameDay).Select(day => day.DayId).ToHashSet();
        return larpEvent.Participants.Any(participant =>
            participant.CharacterId == characterId && participant.DayIds.Any(dayIds.Contains));
    }
}
