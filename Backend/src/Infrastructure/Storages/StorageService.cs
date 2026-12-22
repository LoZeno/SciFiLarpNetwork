using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// The owner's view of their Storage. The first time the owner opens it, its stream is started with its random
/// identifier; two first openings start the same stream, so only one identifier is ever stored.
/// </summary>
internal sealed class StorageService(
    AttributedSessionFactory sessions,
    StorageChanges changes,
    IContentBlockService contentBlocks) : IStorageService
{
    public async Task<StorageResult<StorageDetails>> GetStorageAsync(StorageOwner owner,
        CancellationToken cancellationToken = default)
    {
        await using (var query = sessions.QuerySession())
        {
            if (!await query.HasStorageNetworkAsync(owner, cancellationToken))
            {
                return new StorageResult<StorageDetails>(StorageOutcome.Closed, null);
            }
        }

        var storage = await OpenAsync(owner, cancellationToken);
        return new StorageResult<StorageDetails>(StorageOutcome.Succeeded, StorageTrees.ToDetails(storage));
    }

    public async Task<StorageResult<StorageFileDetails>> GetFileAsync(StorageOwner owner, Guid fileId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (!await query.HasStorageNetworkAsync(owner, cancellationToken))
        {
            return new StorageResult<StorageFileDetails>(StorageOutcome.Closed, null);
        }

        var storage = await query.LoadAsync<StorageDocument>(StorageRules.StreamId(owner.CharacterId, owner.NetworkId),
            cancellationToken);
        if (StorageTrees.CurrentFile(storage, fileId) is not { } file)
        {
            return new StorageResult<StorageFileDetails>(StorageOutcome.NotFound, null);
        }

        return new StorageResult<StorageFileDetails>(StorageOutcome.Succeeded,
            new StorageFileDetails(StorageTrees.ToSummary(file), file.Body,
                await contentBlocks.BuildAsync(file.Body, cancellationToken)));
    }

    public async Task<StorageResult<IReadOnlyList<ContentBlock>>> PreviewBodyAsync(StorageOwner owner, Guid? fileId,
        string? body, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (!await query.HasStorageNetworkAsync(owner, cancellationToken))
        {
            return new StorageResult<IReadOnlyList<ContentBlock>>(StorageOutcome.Closed, null);
        }

        var storage = fileId is null
            ? null
            : await query.LoadAsync<StorageDocument>(StorageRules.StreamId(owner.CharacterId, owner.NetworkId),
                cancellationToken);
        var keptMedia = fileId is { } id ? StorageTrees.CurrentFile(storage, id)?.MediaIds ?? [] : [];
        return StorageBodies.CheckWritten(body, keptMedia).Problem is { } invalid
            ? new StorageResult<IReadOnlyList<ContentBlock>>(invalid, null)
            : new StorageResult<IReadOnlyList<ContentBlock>>(StorageOutcome.Succeeded,
                await contentBlocks.BuildAsync(body!, cancellationToken));
    }

    private async Task<StorageDocument> OpenAsync(StorageOwner owner, CancellationToken cancellationToken)
    {
        var streamId = StorageRules.StreamId(owner.CharacterId, owner.NetworkId);
        await using (var query = sessions.QuerySession())
        {
            if (await query.LoadAsync<StorageDocument>(streamId, cancellationToken) is { } existing)
            {
                return existing;
            }
        }

        await using (var session = sessions.OpenSession(owner.CharacterId.ToString("D")))
        {
            session.Events.StartStream<StorageDocument>(streamId, changes.Created(owner, streamId));
            try
            {
                await session.SaveChangesAsync(cancellationToken);
            }
            catch (ExistingStreamIdCollisionException)
            {
                // Another first use started the stream; its identifier is the Storage's.
            }
        }

        await using var reread = sessions.QuerySession();
        return (await reread.LoadAsync<StorageDocument>(streamId, cancellationToken))!;
    }
}
