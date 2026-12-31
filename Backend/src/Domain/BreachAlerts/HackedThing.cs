using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>Something a hacker opened, copied or changed, which tracking can find.</summary>
/// <param name="NodeLabel">The label of the inbox or Storage it is in; <see langword="null"/> for one of those, and for a
/// story.</param>
/// <param name="Name">What a defender is told. It never holds a character's name, a message's title or any text.</param>
/// <param name="TargetName">The name for the hacking log, with the character it belongs to. No player sees it.</param>
public sealed record HackedThing(HackingTarget Target, Guid ItemId, string? NodeLabel, string Name, string TargetName)
{
    public bool IsSameAs(HackedThing other) => Target == other.Target && ItemId == other.ItemId;
}
