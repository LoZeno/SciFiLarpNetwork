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
        Guid? eventId,
        DateOnly gameDay,
        CancellationToken cancellationToken)
    {
        var player = await query.LoadAsync<PlayerDocument>(character.PlayerId, cancellationToken);
        var larpEvent = eventId is { } id ? await query.LoadAsync<LarpEventDocument>(id, cancellationToken) : null;
        var defaultNetworkId = await query.LoadDefaultNetworkIdAsync(cancellationToken);
        var networks = new CharacterNetworkSet(character.NetworkIds, character.HasDefaultNetwork).Held(defaultNetworkId);
        return new SignInCandidate(
            character is { Status: CharacterStatus.Active, IsArchived: false },
            player is { Status: PlayerStatus.Active, IsArchived: false },
            larpEvent is not null && IsRegisteredFor(larpEvent, character.Id, gameDay),
            networks);
    }

    /// <returns>The first event, by number, that the character is registered for on <paramref name="gameDay"/>.</returns>
    public static async Task<Guid?> FindRegisteredEventIdAsync(
        IQuerySession query,
        Guid characterId,
        DateOnly gameDay,
        CancellationToken cancellationToken)
    {
        var larpEvents = await query.Query<LarpEventDocument>()
            .Where(larpEvent => larpEvent.Participants.Any(participant => participant.CharacterId == characterId))
            .OrderBy(larpEvent => larpEvent.Number)
            .ToListAsync(cancellationToken);
        return larpEvents.FirstOrDefault(larpEvent => IsRegisteredFor(larpEvent, characterId, gameDay))?.Id;
    }

    /// <returns>Every character registered for <paramref name="gameDay"/>, in any event.</returns>
    public static async Task<IReadOnlySet<Guid>> LoadRegisteredCharacterIdsAsync(
        IQuerySession query,
        DateOnly gameDay,
        CancellationToken cancellationToken)
    {
        var larpEvents = await query.Query<LarpEventDocument>()
            .Where(larpEvent => larpEvent.Days.Any(day => day.Date == gameDay))
            .ToListAsync(cancellationToken);
        return larpEvents
            .SelectMany(larpEvent => larpEvent.Participants
                .Where(participant => IsRegisteredFor(larpEvent, participant.CharacterId, gameDay)))
            .Select(participant => participant.CharacterId)
            .ToHashSet();
    }

    private static bool IsRegisteredFor(LarpEventDocument larpEvent, Guid characterId, DateOnly gameDay)
    {
        var dayIds = larpEvent.Days.Where(day => day.Date == gameDay).Select(day => day.DayId).ToHashSet();
        return larpEvent.Participants.Any(participant =>
            participant.CharacterId == characterId && participant.DayIds.Any(dayIds.Contains));
    }
}
