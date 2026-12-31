namespace SciFiLarpNetwork.Backend.Api.BreachAlerts;

/// <param name="AlertId">What the challenge for what was hacked is played against.</param>
/// <param name="OriginTargetId">What the challenge for the origin is played against; left out unless the breach is remote.</param>
/// <param name="TerminalName">The breached terminal; left out for a remote breach.</param>
/// <param name="CooldownSeconds">How long a failure still blocks tracking; left out for no wait.</param>
/// <param name="Origin">The device a remote breach came from, once found.</param>
public sealed record BreachAlertProperties(
    Guid AlertId,
    Guid? OriginTargetId,
    string? TerminalName,
    DateTimeOffset RaisedAtUtc,
    bool IsNew,
    int? CooldownSeconds,
    string? Origin,
    IReadOnlyList<BreachFindingProperties> Findings);
