using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>The files of open Storages, whose text a hacker can copy and whose pictures and videos they can load.</summary>
internal sealed class BreachStorageFiles(BreachStorageReader storages) : IBreachCopySource, IBreachMediaSource
{
    public HackingTarget Kind => HackingTarget.PersonalFile;

    public async Task<BreachCopy?> FindAsync(IQuerySession session, OpenBreach breach, Guid sourceId,
        CancellationToken cancellationToken) =>
        await storages.FindHolderAsync(session, breach, sourceId, cancellationToken) is { } access
        && access.FindReadableFile(sourceId) is { } file
        && access.Describe(Kind, sourceId) is { } item
            ? new BreachCopy(file.Title, file.Body, item)
            : null;

    public async Task<bool> ShowsAsync(IQuerySession session, OpenBreach breach, Guid mediaId,
        CancellationToken cancellationToken) =>
        (await storages.ListOpenWithMediaAsync(session, breach, mediaId, cancellationToken)).Any(access =>
            access.Storage.Files.Any(file => file.MediaIds.Contains(mediaId) && access.FindReadableFile(file.Id) is not null));
}
