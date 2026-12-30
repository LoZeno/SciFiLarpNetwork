using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.Breaches;

/// <summary>Rules of the simulated breach of a network (SPEC-68).</summary>
public static class BreachRules
{
    /// <summary>How long the server waits to hear from the hacker's page before the connection is closed.</summary>
    public static readonly TimeSpan MaximumSilence = TimeSpan.FromMinutes(2);

    public const int NodePageSize = 20;

    private static readonly Guid StreamNamespace = new("5b0f6c3e-9d14-4a7e-8f52-61c7a0be93d4");

    /// <summary>
    /// The one stream of a character's breaches of a network, so a second breach always meets the first and ends it.
    /// </summary>
    public static Guid StreamId(Guid characterId, Guid networkId) =>
        NameBasedIds.Create(StreamNamespace, $"{characterId:D}/{networkId:D}");
}
