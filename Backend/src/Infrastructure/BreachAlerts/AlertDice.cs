using System.Security.Cryptography;
using SciFiLarpNetwork.Backend.Application.BreachAlerts;

namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts;

internal sealed class AlertDice : IAlertDice
{
    public int Roll() => RandomNumberGenerator.GetInt32(100);
}
