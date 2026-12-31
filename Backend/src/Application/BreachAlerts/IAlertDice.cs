namespace SciFiLarpNetwork.Backend.Application.BreachAlerts;

/// <summary>The chance in whether a defender notices a breach, so tests can fix it.</summary>
public interface IAlertDice
{
    /// <returns>A number from 0 to 99, each as likely. A roll below the percent chance raises the alert.</returns>
    int Roll();
}
