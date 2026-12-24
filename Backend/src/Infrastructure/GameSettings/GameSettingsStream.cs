using SciFiLarpNetwork.Backend.Application.GameSettings;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings;

/// <summary>What sets one section of the game settings apart from the others.</summary>
/// <param name="StreamId">The well-known id of the section's only stream.</param>
/// <param name="Defaults">The values in force while the stream has no event.</param>
/// <param name="Check">Whether the values may be saved, and why not.</param>
/// <param name="ToEvent">Makes the event that saves the values at a time.</param>
internal sealed record GameSettingsStream<TValues, TDocument>(
    Guid StreamId,
    TValues Defaults,
    Func<TValues, GameSettingsOutcome> Check,
    Func<TValues, DateTimeOffset, object> ToEvent,
    Func<TDocument, GameSettingsSection<TValues>> ToSection);
