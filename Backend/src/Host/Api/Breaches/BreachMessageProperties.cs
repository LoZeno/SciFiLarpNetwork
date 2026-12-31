namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>A message in the list of a breached inbox.</summary>
/// <param name="PlaceId">
/// The message in this view of this inbox. The same message elsewhere has another one, though its time is the same.
/// </param>
/// <param name="Title">Left out while the message is locked.</param>
/// <param name="Addresses">The sender of a received message, or the recipients of a sent one as they were given.</param>
/// <param name="IsHidden">Whether the owner of the inbox hid the message from this view.</param>
/// <param name="IsLocked">Whether the message needs its own hack; it can then be neither read nor copied.</param>
/// <param name="Level">The level of the lock, only while the game settings show levels to hackers (SPEC-26).</param>
public sealed record BreachMessageProperties(
    Guid PlaceId,
    string? Title,
    IReadOnlyList<string> Addresses,
    DateTimeOffset SentAtUtc,
    bool IsHidden,
    bool IsLocked,
    int? Level);
