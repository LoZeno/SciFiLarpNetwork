using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <summary>
/// A datapad with every folder and file it ever had. Removed ones are kept and marked so their identifiers are never
/// used again; a removed file keeps no body and no media, since the event stream already holds its history.
/// </summary>
/// <param name="AccessCode">Upper case; unique, so no two datapads share one.</param>
/// <param name="MediaIds">The library media the current files use, each once.</param>
/// <param name="SearchText">The normalized name, description, current folder names, and current file titles and bodies,
/// searched by the datapad list.</param>
/// <param name="DetailsVersion">The stream version of the creation or of the last change of the datapad's own details.</param>
public sealed record DatapadDocument(
    Guid Id,
    string Name,
    string NormalizedName,
    string? Description,
    string AccessCode,
    int HackingDifficulty,
    StoredDatapadFolder[] Folders,
    StoredDatapadFile[] Files,
    Guid[] MediaIds,
    string SearchText,
    bool IsArchived,
    long DetailsVersion)
{
    /// <summary>
    /// Every change that can open or close a lock, oldest first. Read it with <see cref="DatapadLevelHistory"/>: documents
    /// stored before SPEC-37 have none.
    /// </summary>
    public ContentLevelChange[] LevelChanges { get; init; } = [];

    /// <summary>Whether players may change the datapad. Documents stored before SPEC-66 are read-only.</summary>
    public bool IsReadWrite { get; init; }

    /// <summary>The datapad stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }

    /// <summary>A new datapad, before the projection works out its search text.</summary>
    internal static DatapadDocument New(DatapadCreated created, long version) =>
        new(created.DatapadId, created.Name, created.NormalizedName, created.Description, created.AccessCode,
            created.HackingDifficulty, [], [], [], string.Empty, IsArchived: false, version)
        {
            IsReadWrite = created.IsReadWrite
        };
}
