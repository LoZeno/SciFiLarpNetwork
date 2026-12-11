namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <summary>Finds whose access code was entered or scanned.</summary>
public interface IAccessCodeService
{
    /// <summary>
    /// Finds the holder of <paramref name="code"/>, typed in any case, with or without hyphens and spaces. The code must
    /// be the character's current code for its event, and <paramref name="gameDay"/> one of that event's days.
    /// </summary>
    /// <returns>The holder, or <see langword="null"/> when the code is malformed, unknown, replaced, or not valid on
    /// <paramref name="gameDay"/>.</returns>
    Task<AccessCodeHolder?> FindAsync(string code, DateOnly gameDay, CancellationToken cancellationToken = default);
}
