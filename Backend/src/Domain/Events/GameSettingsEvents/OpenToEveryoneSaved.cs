using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;

/// <summary>Replaces every Open to everyone switch. The values are complete, and restoring the defaults saves them the same way.</summary>
public sealed record OpenToEveryoneSaved(OpenToEveryone Values, DateTimeOffset OccurredAtUtc);
