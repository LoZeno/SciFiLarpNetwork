namespace SciFiLarpNetwork.Backend.Domain.Breaches;

/// <summary>A challenge won against a message in one view of one inbox.</summary>
/// <param name="Level">The level that was beaten.</param>
/// <param name="InboxVersion">The version of the inbox at that moment.</param>
public sealed record MessageHack(int Level, long InboxVersion);
