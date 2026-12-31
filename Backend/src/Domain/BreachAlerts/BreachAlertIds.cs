using System.Globalization;
using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>Identifiers made from what they stand for, so that each such thing exists once (SPEC-70).</summary>
public static class BreachAlertIds
{
    private static readonly Guid HackerDays = new("0e7c1c52-3a0d-4c4b-9d1f-8f4b6a2e7d10");

    private static readonly Guid Alerts = new("7d2f9a86-51be-4f3c-a7e4-1c0b93d8e625");

    private static readonly Guid Origins = new("b46a3e19-c8f7-4d25-8b90-52ea7f16cd3b");

    /// <summary>What a hacker does in one network on one game day, across all their breaches of it.</summary>
    public static Guid HackerDay(Guid hackerId, Guid networkId, DateOnly gameDay) =>
        NameBasedIds.Create(HackerDays,
            $"{hackerId:D}/{networkId:D}/{gameDay.ToString("O", CultureInfo.InvariantCulture)}");

    /// <summary>The one alert a defender can get for a breach.</summary>
    public static Guid Alert(Guid breachId, Guid defenderId) =>
        NameBasedIds.Create(Alerts, $"{breachId:D}/{defenderId:D}");

    /// <summary>What a challenge for the origin of a remote hack is played against; the alert itself stands for what was
    /// hacked.</summary>
    public static Guid OriginTarget(Guid alertId) => NameBasedIds.Create(Origins, alertId.ToString("D"));
}
