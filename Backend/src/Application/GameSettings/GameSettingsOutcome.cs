namespace SciFiLarpNetwork.Backend.Application.GameSettings;

public enum GameSettingsOutcome
{
    Succeeded,
    InvalidWaitTime,
    StaleVersion,
    PersistenceFailed
}
