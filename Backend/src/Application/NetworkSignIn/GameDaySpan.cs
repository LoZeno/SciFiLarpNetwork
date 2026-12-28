namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <param name="EndsAtUtc">The first moment that is no longer in the game day.</param>
public sealed record GameDaySpan(DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc);
