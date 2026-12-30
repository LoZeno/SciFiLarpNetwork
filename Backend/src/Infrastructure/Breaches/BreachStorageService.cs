using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class BreachStorageService(
    AttributedSessionFactory sessions,
    BreachStorageReader storages,
    BreachItemOpenings openings,
    IContentBlockService contentBlocks) : IBreachStorageService
{
    public async Task<BreachStorageResult<BreachStorage>> GetAsync(OpenBreach breach, Guid nodeId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var (refusal, access) = await storages.FindAsync(session, breach, nodeId, cancellationToken);
        return new BreachStorageResult<BreachStorage>(refusal, access is null ? null : Read(access));
    }

    public Task<BreachStorageResult<BreachFileDetails>> OpenFileAsync(OpenBreach breach, Guid nodeId, Guid fileId,
        CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(() => TryOpenFileAsync(breach, nodeId, fileId, cancellationToken));

    public Task<BreachNodeRefusal?> MarkDecodedAsync(OpenBreach breach, Guid nodeId, Guid fileId,
        CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(() => TryMarkDecodedAsync(breach, nodeId, fileId, cancellationToken));

    private async Task<BreachStorageResult<BreachFileDetails>> TryOpenFileAsync(OpenBreach breach, Guid nodeId, Guid fileId,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        var (refusal, access) = await storages.FindAsync(session, breach, nodeId, cancellationToken);
        if (access is null)
        {
            return new BreachStorageResult<BreachFileDetails>(refusal);
        }

        if (access.Describe(HackingTarget.PersonalFile, fileId) is not { } item)
        {
            return new BreachStorageResult<BreachFileDetails>(BreachNodeRefusal.FileNotFound);
        }

        if (access.FindReadableFile(fileId) is not { } file)
        {
            return new BreachStorageResult<BreachFileDetails>(BreachNodeRefusal.FileLocked);
        }

        if (!await openings.TryAppendReadAsync(session, breach, item, access.Storage.Version, cancellationToken))
        {
            return new BreachStorageResult<BreachFileDetails>(BreachNodeRefusal.BreachEnded);
        }

        await session.SaveChangesAsync(cancellationToken);
        return new BreachStorageResult<BreachFileDetails>(null, new BreachFileDetails(nodeId, file.Id, file.Title,
            file.CreatedAtUtc, file.ChangedAtUtc, await contentBlocks.BuildAsync(file.Body, cancellationToken),
            access.IsDecodingDue(file.Id)));
    }

    private async Task<BreachNodeRefusal?> TryMarkDecodedAsync(OpenBreach breach, Guid nodeId, Guid fileId,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(breach.CharacterId.ToString("D"));
        var (refusal, access) = await storages.FindAsync(session, breach, nodeId, cancellationToken);
        if (access is null)
        {
            return refusal;
        }

        if (access.FindReadableFile(fileId) is null)
        {
            return BreachNodeRefusal.FileNotFound;
        }

        if (access.IsDecodingDue(fileId)
            && !await openings.TryAppendDecodedAsync(session, breach, fileId, cancellationToken))
        {
            return BreachNodeRefusal.BreachEnded;
        }

        await session.SaveChangesAsync(cancellationToken);
        return null;
    }

    private static BreachStorage Read(BreachStorageAccess access) =>
        new(access.Node.NodeId, access.Node.Label,
            [
                .. access.Storage.Folders.Select(folder => (Folder: folder, Access: access.Find(folder.Id)))
                    .Where(found => found.Access is not null)
                    .Select(found => new BreachFolder(found.Folder.Id, found.Folder.ParentFolderId, found.Folder.Name,
                        !found.Access!.IsOpen, found.Access.Level, found.Folder.CreatedAtUtc, found.Folder.ChangedAtUtc))
            ],
            [
                .. access.Storage.Files.Select(file => (File: file, Access: access.Find(file.Id)))
                    .Where(found => found.Access is not null)
                    .Select(found => new BreachFile(found.File.Id, found.File.ParentFolderId, found.File.Title,
                        !found.Access!.IsOpen, found.Access.Level, found.File.CreatedAtUtc, found.File.ChangedAtUtc))
            ]);
}
