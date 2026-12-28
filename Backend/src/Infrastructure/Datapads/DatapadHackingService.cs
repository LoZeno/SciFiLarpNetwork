using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

internal sealed class DatapadHackingService(
    AttributedSessionFactory sessions,
    IDatapadReaderService datapads,
    IGameSettingsService<HackingSettings> hackingSettings,
    TimeProvider timeProvider) : IDatapadHackingService
{
    public async Task<DatapadReaderResult<OpenedDatapad>> OpenAsync(DatapadReader reader, string? code,
        CancellationToken cancellationToken = default)
    {
        var result = await datapads.OpenAsync(reader, code, cancellationToken);
        return result.Value is { } opened ? await GetOpenedAsync(reader, opened.OpeningId, cancellationToken) : result;
    }

    public async Task<DatapadReaderResult<OpenedDatapad>> GetOpenedAsync(DatapadReader reader, Guid openingId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.FindOpenedDatapadAsync(reader.CharacterSessionId, openingId, cancellationToken) is not { } datapad)
        {
            return new DatapadReaderResult<OpenedDatapad>(DatapadReaderOutcome.NoLongerWorks, null);
        }

        var access = await session.LoadAccessAsync(reader.CharacterId, datapad, timeProvider.GetUtcNow(), cancellationToken);
        var settings = await hackingSettings.GetAsync(cancellationToken);
        return new DatapadReaderResult<OpenedDatapad>(DatapadReaderOutcome.Succeeded,
            OpenedDatapads.Read(access, openingId, settings.Values.ShowLevelsToHackers));
    }
}
