using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.GameSettings;

internal static class GameSettingsStreams
{
    public static GameSettingsStream<WaitTimes, WaitTimesDocument> WaitTimes { get; } = new(
        WaitTimesDocument.StreamId,
        Domain.GameSettings.WaitTimes.Default,
        values => values.IsValid() ? GameSettingsOutcome.Succeeded : GameSettingsOutcome.InvalidWaitTime,
        (values, now) => new WaitTimesSaved(values, now),
        document => new GameSettingsSection<WaitTimes>(document.Values, document.Version));

    public static GameSettingsStream<FailureUsesUpInputs, FailureUsesUpInputsDocument> FailureUsesUpInputs { get; } = new(
        FailureUsesUpInputsDocument.StreamId,
        Domain.GameSettings.FailureUsesUpInputs.Default,
        _ => GameSettingsOutcome.Succeeded,
        (values, now) => new FailureUsesUpInputsSaved(values, now),
        document => new GameSettingsSection<FailureUsesUpInputs>(document.Values, document.Version));

    public static GameSettingsStream<OpenToEveryone, OpenToEveryoneDocument> OpenToEveryone { get; } = new(
        OpenToEveryoneDocument.StreamId,
        Domain.GameSettings.OpenToEveryone.Default,
        _ => GameSettingsOutcome.Succeeded,
        (values, now) => new OpenToEveryoneSaved(values, now),
        document => new GameSettingsSection<OpenToEveryone>(document.Values, document.Version));

    public static GameSettingsStream<HackingSettings, HackingSettingsDocument> Hacking { get; } = new(
        HackingSettingsDocument.StreamId,
        HackingSettings.Default,
        HackingSettingsCheck.Of,
        (values, now) => new HackingSettingsSaved(values, now),
        document => new GameSettingsSection<HackingSettings>(document.Values, document.Version));
}
