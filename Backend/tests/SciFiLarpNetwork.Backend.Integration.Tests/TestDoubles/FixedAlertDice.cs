using SciFiLarpNetwork.Backend.Application.BreachAlerts;

namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

/// <summary>Always rolls the same number, and counts the rolls. By default nobody notices a breach by a chance under 100.</summary>
public sealed class FixedAlertDice : IAlertDice
{
    private const int NobodyNotices = 99;

    private int rolls;

    public int Number { get; set; } = NobodyNotices;

    public int Rolls => Volatile.Read(ref rolls);

    public int Roll()
    {
        Interlocked.Increment(ref rolls);
        return Number;
    }

    public void Reset()
    {
        Number = NobodyNotices;
        Interlocked.Exchange(ref rolls, 0);
    }
}
