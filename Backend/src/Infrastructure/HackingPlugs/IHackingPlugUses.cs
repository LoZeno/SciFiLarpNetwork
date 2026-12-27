using Marten;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <summary>Spends a use of a plug when a hacking challenge starts (SPEC-27).</summary>
public interface IHackingPlugUses
{
    /// <summary>
    /// Finds the plug by its code, checks it, and appends its use to <paramref name="session"/>; a refused plug appends
    /// nothing. The caller appends the start of the challenge to the same session and saves it once, so both are saved or
    /// neither is.
    /// </summary>
    /// <remarks>
    /// When that save fails with a <see cref="JasperFx.ConcurrencyException"/>, nothing was spent and the plug may have
    /// changed: start the challenge again in a new session. Of two challenges that race for the last use, the second one
    /// is then refused as exhausted.
    /// </remarks>
    /// <param name="code">The code as the player typed it, or as scanned from the plug's card.</param>
    Task<PlugApplication> ApplyAsync(IDocumentSession session, string? code, PlugChallenge challenge,
        CancellationToken cancellationToken = default);
}
