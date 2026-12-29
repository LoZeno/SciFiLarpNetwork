using SciFiLarpNetwork.Backend.Domain.Networks;

namespace SciFiLarpNetwork.Backend.Application.Networks;

/// <summary>The editable details of a network. The code is set once, at creation.</summary>
/// <param name="ProtectionLevel">What a hacker must beat to breach the network (SPEC-68).</param>
public sealed record NetworkDefinition(
    string Name,
    string? Description,
    NetworkTheme Theme,
    int ProtectionLevel = NetworkProtection.DefaultLevel);
