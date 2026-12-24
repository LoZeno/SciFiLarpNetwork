using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

public sealed record OpenToEveryoneDocument(Guid Id, OpenToEveryone Values)
{
    /// <summary>The well-known id of the section's only stream.</summary>
    public static readonly Guid StreamId = new("d5bb366a-9834-4056-acc1-35b08ba9dc64");

    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
