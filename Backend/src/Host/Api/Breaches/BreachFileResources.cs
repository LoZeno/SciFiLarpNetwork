using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>Builds the Siren representations of the files of a breached Storage (WEBFORM-11).</summary>
/// <param name="showsLevels">Whether hackers see the levels of locks as numbers.</param>
internal sealed class BreachFileResources(IApplicationText text, string pathBase, bool showsLevels)
{
    private readonly BreachActions actions = new(text);

    private string BreachPath => $"{new DeviceResources(text, pathBase).DevicePath}/breach";

    public SirenEntity<BreachFilesProperties> Files(BreachStorage storage) =>
        new()
        {
            Class = ["breach-files", "collection"],
            Properties = new BreachFilesProperties(storage.NodeId, storage.Label),
            Entities =
            [
                .. storage.Folders.Select(folder => new SirenSubEntity
                {
                    Rel = [SirenRelations.BreachFolder],
                    Class = ["breach-folder"],
                    Properties = SirenJson.ToElement(new BreachFolderProperties(folder.FolderId, folder.ParentFolderId,
                        folder.Name, folder.IsLocked, LevelOf(folder.IsLocked, folder.Level), folder.CreatedAtUtc,
                        folder.ChangedAtUtc))
                }),
                .. storage.Files.Select(file => new SirenSubEntity
                {
                    Rel = [SirenRelations.BreachFile],
                    Class = ["breach-file"],
                    Properties = SirenJson.ToElement(new BreachFileProperties(file.FileId, file.ParentFolderId, file.Title,
                        file.IsLocked, LevelOf(file.IsLocked, file.Level), file.CreatedAtUtc, file.ChangedAtUtc)),
                    Actions = file.IsLocked
                        ? null
                        : [actions.Post("open-file", $"{FilePath(storage.NodeId, file.FileId)}/open", "breach.openFile")]
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = FilesPath(storage.NodeId) },
                new SirenLink { Rel = [SirenRelations.BreachNodes], Href = $"{BreachPath}/nodes" },
                new SirenLink { Rel = [SirenRelations.Breach], Href = BreachPath }
            ]
        };

    /// <remarks>It has no address of its own to read again: every reading goes through <c>open-file</c>.</remarks>
    public SirenEntity<OpenBreachFileProperties> OpenFile(BreachFileDetails file) =>
        new()
        {
            Class = ["breach-file"],
            Properties = new OpenBreachFileProperties(file.FileId, file.Title, file.CreatedAtUtc, file.ChangedAtUtc,
                ContentBlockProperties.From(file.BodyBlocks)),
            Links =
            [
                new SirenLink { Rel = [SirenRelations.BreachFiles], Href = FilesPath(file.NodeId) },
                new SirenLink { Rel = [SirenRelations.Breach], Href = BreachPath },
                new SirenLink { Rel = [SirenRelations.MediaContent], Href = $"{BreachPath}/media/{{mediaId}}/content" }
            ],
            Actions =
            [
                actions.CopyToDatapad(BreachPath, HackingTarget.PersonalFile, file.FileId),
                .. file.IsDecodingDue ? [actions.MarkDecoded(FilePath(file.NodeId, file.FileId))] : Array.Empty<SirenAction>()
            ]
        };

    private int? LevelOf(bool isLocked, int level) => showsLevels && isLocked ? level : null;

    private string FilesPath(Guid nodeId) => $"{BreachPath}/nodes/{nodeId:D}/files";

    private string FilePath(Guid nodeId, Guid fileId) => $"{FilesPath(nodeId)}/{fileId:D}";
}
