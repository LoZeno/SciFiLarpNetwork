namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>What a hacker needs to plant a story in the breached network now.</summary>
/// <param name="TargetId">What the challenge is played against.</param>
/// <param name="IsLocked">Whether a challenge must be won first.</param>
/// <param name="Level">How hard that challenge is.</param>
public sealed record BreachPlanting(Guid TargetId, bool IsLocked, int Level);
