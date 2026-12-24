using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

public sealed record FailureUsesUpInputsDocument(Guid Id, FailureUsesUpInputs Values)
{
    /// <summary>The well-known id of the section's only stream.</summary>
    public static readonly Guid StreamId = new("293bea83-2674-4dc8-943a-93aa4db988ff");

    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
