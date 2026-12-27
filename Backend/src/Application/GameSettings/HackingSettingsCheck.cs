using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Application.GameSettings;

/// <summary>Whether hacking settings may be saved or previewed, and why not.</summary>
public static class HackingSettingsCheck
{
    public static GameSettingsOutcome Of(HackingSettings values) =>
        !values.IsWithinLimits() ? GameSettingsOutcome.InvalidHackingSetting
        : !values.AskForAHit() ? GameSettingsOutcome.NoRequiredHits
        : !values.GiveLevelOneEnoughTime() ? GameSettingsOutcome.HackingTimeTooShort
        : GameSettingsOutcome.Succeeded;
}
