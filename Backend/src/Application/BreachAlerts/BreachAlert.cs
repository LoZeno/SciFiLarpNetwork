namespace SciFiLarpNetwork.Backend.Application.BreachAlerts;

/// <summary>An alert as its defender sees it. It names nobody.</summary>
/// <param name="AlertId">Also what the challenge for what was hacked is played against.</param>
/// <param name="OriginTargetId">What the challenge for the origin is played against; <see langword="null"/> unless the breach is
/// remote.</param>
/// <param name="TerminalName">The device the hacker used; <see langword="null"/> for a remote breach, whose origin must be
/// found.</param>
/// <param name="IsNew">Whether the defender has not seen it yet, on any device.</param>
/// <param name="CooldownLeft">How long a failure still blocks tracking, or <see langword="null"/>.</param>
/// <param name="Origin">The device of a remote breach, once this defender has found it.</param>
/// <param name="Findings">What this defender found through this alert, newest first.</param>
public sealed record BreachAlert(
    Guid AlertId,
    Guid? OriginTargetId,
    string? TerminalName,
    DateTimeOffset RaisedAtUtc,
    bool IsNew,
    TimeSpan? CooldownLeft,
    string? Origin,
    IReadOnlyList<BreachFinding> Findings);
