using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;

/// <summary>Replaces every Failure uses up the inputs switch. The values are complete, and restoring the defaults saves them the same way.</summary>
public sealed record FailureUsesUpInputsSaved(FailureUsesUpInputs Values, DateTimeOffset OccurredAtUtc);
