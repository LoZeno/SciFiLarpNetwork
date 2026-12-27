namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <param name="FirstKey">The number of the first key; the first key of a challenge is 1.</param>
/// <param name="NoneLeft">The player has no more keys to send, so the server need not wait for late ones.</param>
public sealed record KeyGroup(int FirstKey, string Keys, bool NoneLeft = false);
