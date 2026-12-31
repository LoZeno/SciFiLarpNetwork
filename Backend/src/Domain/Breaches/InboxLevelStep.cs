namespace SciFiLarpNetwork.Backend.Domain.Breaches;

/// <summary>A protection level an inbox had, until the next step.</summary>
/// <param name="Version">The version of the inbox that brought the level.</param>
public sealed record InboxLevelStep(long Version, int Level, DateTimeOffset SinceUtc);
