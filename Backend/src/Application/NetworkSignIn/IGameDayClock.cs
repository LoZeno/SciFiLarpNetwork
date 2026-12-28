namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <summary>The current game day, which ends at <c>Events:GameDayEndsAt</c> (06:00 by default) the next morning.</summary>
public interface IGameDayClock
{
    GameDay Current();

    GameDaySpan SpanOf(DateOnly gameDay);
}
