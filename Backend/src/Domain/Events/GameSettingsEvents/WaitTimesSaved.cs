using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;

/// <summary>Replaces every wait time. The values are complete, and restoring the defaults saves them the same way.</summary>
public sealed record WaitTimesSaved(WaitTimes Values, DateTimeOffset OccurredAtUtc);
