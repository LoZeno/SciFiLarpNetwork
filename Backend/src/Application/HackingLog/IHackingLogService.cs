namespace SciFiLarpNetwork.Backend.Application.HackingLog;

/// <summary>Reads what happened around hacking. Nobody can change or remove an entry.</summary>
public interface IHackingLogService
{
    Task<HackingLogPage> GetEntriesAsync(HackingLogQuery query, CancellationToken cancellationToken = default);
}
