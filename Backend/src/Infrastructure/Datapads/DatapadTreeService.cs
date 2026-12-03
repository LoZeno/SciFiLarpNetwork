using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// Folders and files live in their datapad's stream. Every command fetches that stream for writing, so the tree rules
/// (unique names, moves, the size limit) are decided on the whole datapad and a command that changed it first rejects the
/// commit. Each folder and file keeps the version of its own last change, which an edit or removal is checked against,
/// so changing one file does not refuse an edit of another. A file save that starts using media tells the media through
/// <see cref="MediaReferences"/>.
/// </summary>
internal sealed class DatapadTreeService(
    AttributedSessionFactory sessions,
    MediaReferences mediaReferences,
    TimeProvider timeProvider)
    : IDatapadTreeService
{
    public async Task<DatapadFileDetails?> GetFileAsync(Guid datapadId, Guid fileId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.LoadAsync<DatapadDocument>(datapadId, cancellationToken) is not { } datapad ||
            CurrentFile(datapad, fileId) is not { } file)
        {
            return null;
        }

        var media = file.MediaIds.Length == 0
            ? []
            : (await session.LoadManyAsync<MediaDocument>(cancellationToken, file.MediaIds)).ToDictionary(item => item.Id);
        var administrators = await AdministratorNames.LoadAsync(
            session, media.Values.Select(item => item.UploadedBy), cancellationToken);
        return new DatapadFileDetails(
            datapadId,
            DatapadTrees.ToSummary(datapad, file),
            file.Body,
            [.. file.MediaIds.Where(media.ContainsKey).Select(id => media[id].ToSummary(administrators))]);
    }

    public async Task<DatapadResult<DatapadDetails>> AddFolderAsync(Guid datapadId, Guid folderId,
        DatapadFolderDefinition definition, CancellationToken cancellationToken = default)
    {
        if (folderId == Guid.Empty)
        {
            return Failure(DatapadOutcome.InvalidId);
        }

        if (DatapadValidator.Validate(definition) is { } invalid)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
        if (stream.Aggregate is not { } datapad)
        {
            return Failure(DatapadOutcome.NotFound);
        }

        if (IsIdUsed(datapad, folderId))
        {
            return RepeatedFolder(datapad, folderId, definition);
        }

        var name = definition.Name!.Trim();
        var normalizedName = ContentTree.Normalize(name);
        var placed = new ContentNode(folderId, ContentNodeKind.Folder, definition.ParentFolderId, normalizedName,
            definition.EncryptionLevel);
        if (ToOutcome(ContentTree.CheckPlacement(DatapadTrees.CurrentNodes(datapad), placed)) is { } refused)
        {
            return Failure(refused);
        }

        stream.AppendOne(new DatapadFolderAdded(datapadId, folderId, definition.ParentFolderId, name, normalizedName,
            definition.EncryptionLevel, timeProvider.GetUtcNow()));
        return await CommitAsync(session, datapadId,
            committed => RepeatedFolder(committed, folderId, definition), cancellationToken);
    }

    public async Task<DatapadResult<DatapadDetails>> EditFolderAsync(Guid datapadId, Guid folderId, long expectedVersion,
        DatapadFolderDefinition definition, CancellationToken cancellationToken = default)
    {
        if (DatapadValidator.Validate(definition) is { } invalid)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
        if (stream.Aggregate is not { } datapad || CurrentFolder(datapad, folderId) is not { } folder)
        {
            return Failure(DatapadOutcome.NotFound);
        }

        if (folder.Version != expectedVersion)
        {
            return Failure(DatapadOutcome.ConcurrentChange);
        }

        if (IsSameFolder(folder, definition))
        {
            return Success(datapad);
        }

        var name = definition.Name!.Trim();
        var normalizedName = ContentTree.Normalize(name);
        var placed = new ContentNode(folderId, ContentNodeKind.Folder, definition.ParentFolderId, normalizedName,
            definition.EncryptionLevel);
        if (ToOutcome(ContentTree.CheckPlacement(DatapadTrees.CurrentNodes(datapad), placed)) is { } refused)
        {
            return Failure(refused);
        }

        stream.AppendOne(new DatapadFolderEdited(datapadId, folderId, definition.ParentFolderId, name, normalizedName,
            definition.EncryptionLevel, timeProvider.GetUtcNow()));
        return await CommitAsync(session, datapadId, repeated: null, cancellationToken);
    }

    public async Task<DatapadResult<DatapadDetails>> RemoveFolderAsync(Guid datapadId, Guid folderId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
        if (stream.Aggregate is not { } datapad || CurrentFolder(datapad, folderId) is not { } folder)
        {
            return Failure(DatapadOutcome.NotFound);
        }

        if (folder.Version != expectedVersion)
        {
            return Failure(DatapadOutcome.ConcurrentChange);
        }

        if (ToOutcome(ContentTree.CheckRemoval(DatapadTrees.CurrentNodes(datapad), folderId)) is { } refused)
        {
            return Failure(refused);
        }

        stream.AppendOne(new DatapadFolderRemoved(datapadId, folderId, timeProvider.GetUtcNow()));
        return await CommitAsync(session, datapadId, repeated: null, cancellationToken);
    }

    public async Task<DatapadResult<DatapadDetails>> AddFileAsync(Guid datapadId, Guid fileId, DatapadFileDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (fileId == Guid.Empty)
        {
            return Failure(DatapadOutcome.InvalidId);
        }

        var (invalid, embeds) = Check(definition);
        if (invalid is not null)
        {
            return Failure(invalid.Value);
        }

        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
        if (stream.Aggregate is not { } datapad)
        {
            return Failure(DatapadOutcome.NotFound);
        }

        if (IsIdUsed(datapad, fileId))
        {
            return RepeatedFile(datapad, fileId, definition);
        }

        var values = FileValues.From(fileId, definition, embeds);
        if (await PlaceFileAsync(session, datapad, values, embeds, alreadyUsed: [], cancellationToken) is { } refused)
        {
            return Failure(refused);
        }

        stream.AppendOne(new DatapadFileAdded(datapadId, fileId, values.ParentFolderId, values.Title, values.NormalizedTitle,
            values.Body, values.EncryptionLevel, values.MediaIds, timeProvider.GetUtcNow()));
        return await CommitAsync(session, datapadId, committed => RepeatedFile(committed, fileId, definition),
            cancellationToken);
    }

    public async Task<DatapadResult<DatapadDetails>> EditFileAsync(Guid datapadId, Guid fileId, long expectedVersion,
        DatapadFileDefinition definition, CancellationToken cancellationToken = default)
    {
        var (invalid, embeds) = Check(definition);
        if (invalid is not null)
        {
            return Failure(invalid.Value);
        }

        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
        if (stream.Aggregate is not { } datapad || CurrentFile(datapad, fileId) is not { } file)
        {
            return Failure(DatapadOutcome.NotFound);
        }

        if (file.Version != expectedVersion)
        {
            return Failure(DatapadOutcome.ConcurrentChange);
        }

        if (IsSameFile(file, definition))
        {
            return Success(datapad);
        }

        var values = FileValues.From(fileId, definition, embeds);
        if (await PlaceFileAsync(session, datapad, values, embeds, file.MediaIds, cancellationToken) is { } refused)
        {
            return Failure(refused);
        }

        stream.AppendOne(new DatapadFileEdited(datapadId, fileId, values.ParentFolderId, values.Title, values.NormalizedTitle,
            values.Body, values.EncryptionLevel, values.MediaIds, timeProvider.GetUtcNow()));
        return await CommitAsync(session, datapadId, repeated: null, cancellationToken);
    }

    public async Task<DatapadResult<DatapadDetails>> RemoveFileAsync(Guid datapadId, Guid fileId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
        if (stream.Aggregate is not { } datapad || CurrentFile(datapad, fileId) is not { } file)
        {
            return Failure(DatapadOutcome.NotFound);
        }

        if (file.Version != expectedVersion)
        {
            return Failure(DatapadOutcome.ConcurrentChange);
        }

        stream.AppendOne(new DatapadFileRemoved(datapadId, fileId, timeProvider.GetUtcNow()));
        return await CommitAsync(session, datapadId, repeated: null, cancellationToken);
    }

    /// <summary>
    /// Checks the file's own rules and its body's pictures and videos, which need no stored data, parsing the body once.
    /// </summary>
    private static (DatapadOutcome? Problem, IReadOnlyList<ContentMediaEmbed> Embeds) Check(DatapadFileDefinition definition)
    {
        if (DatapadValidator.Validate(definition) is { } invalid)
        {
            return (invalid, []);
        }

        var scan = ContentBodyMedia.Scan(definition.Body!);
        DatapadOutcome? problem = scan.Problem switch
        {
            ContentBodyMediaProblem.ExternalImage => DatapadOutcome.ExternalImage,
            ContentBodyMediaProblem.MissingText => DatapadOutcome.MissingMediaText,
            ContentBodyMediaProblem.InvalidReference => DatapadOutcome.InvalidMediaReference,
            _ => scan.Embeds.Count > DatapadTexts.MaximumMediaPerFile ? DatapadOutcome.TooManyMedia : null
        };
        return (problem, scan.Embeds);
    }

    /// <summary>Checks the file's place in the tree, then its media, which it tells it now uses.</summary>
    private async Task<DatapadOutcome?> PlaceFileAsync(
        IDocumentSession session,
        DatapadDocument datapad,
        FileValues values,
        IReadOnlyList<ContentMediaEmbed> embeds,
        IReadOnlyCollection<Guid> alreadyUsed,
        CancellationToken cancellationToken)
    {
        var placed = new ContentNode(values.FileId, ContentNodeKind.File, values.ParentFolderId, values.NormalizedTitle,
            values.EncryptionLevel);
        if (ToOutcome(ContentTree.CheckPlacement(DatapadTrees.CurrentNodes(datapad), placed)) is { } refused)
        {
            return refused;
        }

        if (await mediaReferences.ReferenceAsync(session, MediaOrigin.Datapads, values.FileId,
                embeds.Select(embed => embed.MediaId), alreadyUsed, cancellationToken) is not { } media)
        {
            return DatapadOutcome.UnknownMedia;
        }

        return embeds.Any(embed => embed.Options != ContentVideoOptions.None && media[embed.MediaId].Kind == MediaKind.Picture)
            ? DatapadOutcome.OptionsOnPicture
            : null;
    }

    /// <summary>
    /// Commits the command. When the commit loses to another command on the datapad or its media, a repeated addition
    /// that the first copy of the request already committed is answered by <paramref name="repeated"/>.
    /// </summary>
    private async Task<DatapadResult<DatapadDetails>> CommitAsync(
        IDocumentSession session,
        Guid datapadId,
        Func<DatapadDocument, DatapadResult<DatapadDetails>>? repeated,
        CancellationToken cancellationToken)
    {
        if (!await session.TrySaveChangesAsync(cancellationToken))
        {
            await using var query = sessions.QuerySession();
            return repeated is not null &&
                   await query.LoadAsync<DatapadDocument>(datapadId, cancellationToken) is { } committed &&
                   repeated(committed) is { Outcome: DatapadOutcome.Succeeded } answer
                ? answer
                : Failure(DatapadOutcome.ConcurrentChange);
        }

        var saved = await session.LoadAsync<DatapadDocument>(datapadId, CancellationToken.None);
        return Success(saved!);
    }

    private static bool IsIdUsed(DatapadDocument datapad, Guid id) =>
        datapad.Folders.Any(folder => folder.Id == id) || datapad.Files.Any(file => file.Id == id);

    private static DatapadResult<DatapadDetails> RepeatedFolder(DatapadDocument datapad, Guid folderId,
        DatapadFolderDefinition definition) =>
        CurrentFolder(datapad, folderId) is { } folder && IsSameFolder(folder, definition)
            ? Success(datapad)
            : Failure(DatapadOutcome.IdInUse);

    private static DatapadResult<DatapadDetails> RepeatedFile(DatapadDocument datapad, Guid fileId,
        DatapadFileDefinition definition) =>
        CurrentFile(datapad, fileId) is { } file && IsSameFile(file, definition)
            ? Success(datapad)
            : Failure(DatapadOutcome.IdInUse);

    private static bool IsSameFolder(StoredDatapadFolder folder, DatapadFolderDefinition definition) =>
        folder.ParentFolderId == definition.ParentFolderId &&
        folder.Name == definition.Name!.Trim() &&
        folder.EncryptionLevel == definition.EncryptionLevel;

    private static bool IsSameFile(StoredDatapadFile file, DatapadFileDefinition definition) =>
        file.ParentFolderId == definition.ParentFolderId &&
        file.Title == definition.Title!.Trim() &&
        file.Body == definition.Body &&
        file.EncryptionLevel == definition.EncryptionLevel;

    private static StoredDatapadFolder? CurrentFolder(DatapadDocument datapad, Guid folderId) =>
        datapad.Folders.FirstOrDefault(folder => folder.Id == folderId && !folder.IsRemoved);

    private static StoredDatapadFile? CurrentFile(DatapadDocument datapad, Guid fileId) =>
        datapad.Files.FirstOrDefault(file => file.Id == fileId && !file.IsRemoved);

    private static DatapadOutcome? ToOutcome(ContentTreeProblem problem) =>
        problem switch
        {
            ContentTreeProblem.UnknownFolder => DatapadOutcome.UnknownFolder,
            ContentTreeProblem.NameAlreadyUsed => DatapadOutcome.NameUsedInFolder,
            ContentTreeProblem.MoveIntoItself => DatapadOutcome.MoveIntoItself,
            ContentTreeProblem.TooManyNodes => DatapadOutcome.TooManyItems,
            ContentTreeProblem.FolderNotEmpty => DatapadOutcome.FolderNotEmpty,
            _ => null
        };

    private static DatapadResult<DatapadDetails> Success(DatapadDocument datapad) =>
        DatapadResult<DatapadDetails>.Success(DatapadTrees.ToDetails(datapad));

    private static DatapadResult<DatapadDetails> Failure(DatapadOutcome outcome) =>
        DatapadResult<DatapadDetails>.Failure(outcome);

    /// <summary>The values a file save stores: the title trimmed, the body as typed.</summary>
    private sealed record FileValues(
        Guid FileId,
        Guid? ParentFolderId,
        string Title,
        string NormalizedTitle,
        string Body,
        int EncryptionLevel,
        Guid[] MediaIds)
    {
        public static FileValues From(Guid fileId, DatapadFileDefinition definition, IReadOnlyList<ContentMediaEmbed> embeds) =>
            new(fileId,
                definition.ParentFolderId,
                definition.Title!.Trim(),
                ContentTree.Normalize(definition.Title),
                definition.Body!,
                definition.EncryptionLevel,
                [.. embeds.Select(embed => embed.MediaId).Distinct()]);
    }
}
