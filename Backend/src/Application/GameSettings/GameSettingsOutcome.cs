namespace SciFiLarpNetwork.Backend.Application.GameSettings;

public enum GameSettingsOutcome
{
    Succeeded,
    InvalidWaitTime,

    /// <summary>A hacking setting is outside its limits.</summary>
    InvalidHackingSetting,

    /// <summary>The hacking settings ask for no hit at difficulty 1.</summary>
    NoRequiredHits,

    /// <summary>The hacking settings give a level 1 hacker less than 10 seconds.</summary>
    HackingTimeTooShort,
    StaleVersion,
    PersistenceFailed
}
