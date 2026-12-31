namespace SciFiLarpNetwork.Backend.Application.BreachAlerts;

/// <summary>The breach alerts of a signed-in character: those of the current event, on the signed-in network (SPEC-70).
/// The hacking challenges do the tracking.</summary>
public interface IBreachAlertService
{
    /// <returns>The newest first.</returns>
    Task<IReadOnlyList<BreachAlert>> ListAsync(Guid characterSessionId, CancellationToken cancellationToken);

    /// <summary>Makes alerts no longer new, on every device. An alert that is not the character's is passed over.</summary>
    Task MarkSeenAsync(Guid characterSessionId, IReadOnlyCollection<Guid> alertIds, CancellationToken cancellationToken);
}
