using Marten;
using Marten.Services;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Logs why the server ended a hacking session. It listens to every commit, because a session can also end in the commit
/// of a won challenge. An end that the hacker or the next player of the device asked for is not logged.
/// </summary>
internal sealed partial class HackingSessionEndLog(ILogger<HackingSessionEndLog> logger) : DocumentSessionListenerBase
{
    public override Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token)
    {
        foreach (var ended in commit.GetEvents().Select(e => e.Data).OfType<HackingSessionEnded>())
        {
            if (ended.Reason is not (HackingSessionEndReason.Left or HackingSessionEndReason.DeviceTakenOver))
            {
                LogEndedByServer(ended.SessionId, ended.CharacterId, ended.DeviceId,
                    ended.Refusal is null ? ended.Reason.ToString() : $"{ended.Reason} ({ended.Refusal})");
            }
        }

        return Task.CompletedTask;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Ended hacking session {SessionId} of character {CharacterId} on device {DeviceId}: {Reason}.")]
    private partial void LogEndedByServer(Guid sessionId, Guid characterId, Guid deviceId, string reason);
}
