using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>The files of open Storages, whose text a hacker can copy and whose pictures and videos they can load.</summary>
internal sealed class BreachStorageFiles(BreachStorageReader storages) : IBreachCopySource, IBreachMediaSource
{
    public HackingTarget Kind => HackingTarget.PersonalFile;

    public async Task<BreachCopy?> FindAsync(IQuerySession session, OpenBreach breach, BreachCopyRequest request,
        CancellationToken cancellationToken) =>
        request.AttachmentId is null
        && await storages.FindHolderAsync(session, breach, request.SourceId, cancellationToken) is { } access
        && access.FindReadableFile(request.SourceId) is { } file
        && access.Describe(Kind, request.SourceId) is { } item
            ? new BreachCopy(file.Title, file.Body, item)
            : null;

    public async Task<bool> ShowsAsync(IQuerySession session, OpenBreach breach, Guid mediaId,
        CancellationToken cancellationToken) =>
        (await storages.ListOpenWithMediaAsync(session, breach, mediaId, cancellationToken)).Any(access =>
            access.Storage.Files.Any(file => file.MediaIds.Contains(mediaId) && access.FindReadableFile(file.Id) is not null));
}
