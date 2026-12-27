using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

public sealed record HackingSettingsDocument(Guid Id, HackingSettings Values)
{
    /// <summary>The well-known id of the section's only stream.</summary>
    public static readonly Guid StreamId = new("7f0c1d52-6b0e-4d0e-9a53-c2f1f5b7e846");

    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
