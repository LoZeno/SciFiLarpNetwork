namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <param name="Date">The game day's date; play after midnight still belongs to the previous date.</param>
/// <param name="EndsAtUtc">When the game day ends, and every session of it with it.</param>
public sealed record GameDay(DateOnly Date, DateTimeOffset EndsAtUtc);
