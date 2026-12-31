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
    private const string JsonType = "application/json";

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
                        : [Post("open-file", $"{FilePath(storage.NodeId, file.FileId)}/open", "breach.openFile")]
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
                Post("copy-to-datapad", $"{BreachPath}/copies", "breach.copyToDatapad",
                    new SirenField { Name = "requestId", Type = "hidden" },
                    new SirenField
                    {
                        Name = "source",
                        Type = "hidden",
                        Value = SirenJson.ToElement(HackingTarget.PersonalFile)
                    },
                    new SirenField { Name = "sourceId", Type = "hidden", Value = SirenJson.ToElement(file.FileId) }),
                .. file.IsDecodingDue
                    ? [Post("mark-decoded", $"{FilePath(file.NodeId, file.FileId)}/decoding", "datapadReader.markDecoded")]
                    : Array.Empty<SirenAction>()
            ]
        };

    private int? LevelOf(bool isLocked, int level) => showsLevels && isLocked ? level : null;

    private string FilesPath(Guid nodeId) => $"{BreachPath}/nodes/{nodeId:D}/files";

    private string FilePath(Guid nodeId, Guid fileId) => $"{FilesPath(nodeId)}/{fileId:D}";

    private SirenAction Post(string name, string href, string titleKey, params IReadOnlyList<SirenField> fields) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = fields.Count == 0 ? null : fields
        };
}
