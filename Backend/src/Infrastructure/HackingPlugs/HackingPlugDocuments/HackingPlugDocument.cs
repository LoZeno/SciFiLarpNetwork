using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;

/// <param name="RemainingUses"><see langword="null"/> for a permanent plug.</param>
public sealed record HackingPlugDocument(
    Guid Id,
    string Name,
    string NormalizedName,
    PlugPower Power,
    PlugUsageMode UsageMode,
    int? RemainingUses,
    bool IsArchived)
{
    /// <summary>The plug stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
