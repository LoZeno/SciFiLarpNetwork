using SciFiLarpNetwork.Backend.Domain.Networks;

namespace SciFiLarpNetwork.Backend.Domain.Events.NetworkEvents;

public sealed record NetworkCreated(
    Guid NetworkId,
    string Code,
    string Name,
    string NormalizedName,
    string? Description,
    NetworkTheme Theme,
    DateTimeOffset OccurredAtUtc)
{
    /// <summary>Events stored before SPEC-68 have none, and mean the default level.</summary>
    public int ProtectionLevel { get; init; } = NetworkProtection.DefaultLevel;
}
