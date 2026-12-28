using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// Datapads, or the folders or the files in them, as things to hack (SPEC-37). The character must have opened the datapad
/// in this session by its card or access code, and everything above the target must be open to them.
/// </summary>
internal sealed class DatapadChallengeTarget(HackingTarget kind, IGameDayClock gameDays, TimeProvider timeProvider)
    : IChallengeTarget
{
    public HackingTarget Kind => kind;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken)
    {
        var datapads = await session.ListOpenedDatapadsAsync(actor.CharacterSessionId, cancellationToken);
        if (datapads.FirstOrDefault(datapad => NameOf(datapad, targetId) is not null) is not { } datapad)
        {
            return null;
        }

        var access = await session.LoadAccessAsync(actor.CharacterId, datapad, timeProvider.GetUtcNow(), cancellationToken);
        return access.Find(targetId) is { } item
            ? new ChallengeTargetState(NameOf(datapad, targetId)!, item.IsOpen ? 0 : item.Level, DatapadId: datapad.Id,
                Version: datapad.Version)
            : null;
    }

    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        Guid? challengeId, CancellationToken cancellationToken)
    {
        if (state is not { Level: > 0, DatapadId: { } datapadId } || challengeId is not { } wonChallengeId)
        {
            return;
        }

        var stream = await session.Events.FetchForWriting<DatapadAccessDocument>(
            DatapadAccess.StreamId(actor.CharacterId, datapadId), cancellationToken);
        stream.AppendOne(new DatapadItemHacked(actor.CharacterId, datapadId, kind, targetId, state.Name, state.Level,
            state.Version, wonChallengeId, actor.NetworkId, actor.DeviceId, gameDays.Current().EndsAtUtc,
            timeProvider.GetUtcNow()));
    }

    /// <returns><see langword="null"/> when the target is not the datapad, or not in it now.</returns>
    private string? NameOf(DatapadDocument datapad, Guid targetId) =>
        kind switch
        {
            HackingTarget.Datapad => datapad.Id == targetId ? datapad.Name : null,
            HackingTarget.DatapadFolder =>
                datapad.Folders.FirstOrDefault(folder => folder.Id == targetId && !folder.IsRemoved)?.Name,
            HackingTarget.DatapadFile => datapad.Files.FirstOrDefault(file => file.Id == targetId && !file.IsRemoved)?.Title,
            _ => throw new InvalidOperationException($"{kind} is not part of a datapad.")
        };
}
