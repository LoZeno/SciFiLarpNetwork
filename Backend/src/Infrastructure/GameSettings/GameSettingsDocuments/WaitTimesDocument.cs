using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

public sealed record WaitTimesDocument(Guid Id, WaitTimes Values)
{
    /// <summary>The well-known id of the section's only stream.</summary>
    public static readonly Guid StreamId = new("442c5fed-69f8-4455-b363-3f0f38f4b155");

    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
