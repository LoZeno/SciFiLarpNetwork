using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Media;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <summary>Builds the Siren representations of the datapads a character reads (WEBFORM-17, WEBFORM-18).</summary>
internal sealed class DatapadReaderResources(IApplicationText text, string pathBase)
{
    private const string JsonType = "application/json";

    private const string ReaderRoute = "/api/v1/device/datapads";

    public static CharacterFeature Feature { get; } =
        new(SirenRelations.DatapadReader, ReaderRoute, "datapads.datapads");

    private string ReaderPath => $"{pathBase}{ReaderRoute}";

    public string OpeningPath(Guid openingId) => $"{ReaderPath}/openings/{openingId:D}";

    public SirenEntity<DatapadReaderProperties> Reader() =>
        new()
        {
            Class = ["datapad-reader"],
            Properties = new DatapadReaderProperties(CopyQrCodes.Length),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ReaderPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" }
            ],
            Actions =
            [
                new SirenAction
                {
                    Name = "open-datapad",
                    Href = $"{ReaderPath}/openings",
                    Method = "POST",
                    Type = JsonType,
                    Title = text.GetLocalizedText("datapadReader.open"),
                    Fields =
                    [
                        new SirenField
                        {
                            Name = "accessCode",
                            Type = "text",
                            Title = text.GetLocalizedText("datapads.accessCode")
                        }
                    ]
                }
            ]
        };

    public SirenEntity<OpenedDatapadProperties> Opened(OpenedDatapad datapad) =>
        new()
        {
            Class = ["opened-datapad"],
            Properties = new OpenedDatapadProperties(datapad.OpeningId, datapad.Name, datapad.IsProtected, datapad.IsReadWrite),
            Entities =
            [
                .. datapad.Folders.Select(folder => new SirenSubEntity
                {
                    Rel = [SirenRelations.DatapadFolder],
                    Class = ["datapad-folder"],
                    Properties = SirenJson.ToElement(folder),
                    Actions = datapad.IsReadWrite && folder is { IsLocked: false, Version: { } version }
                        ? [DeleteAction("delete-datapad-folder", FolderPath(datapad.OpeningId, folder.FolderId), version)]
                        : null
                }),
                .. datapad.Files.Select(file => new SirenSubEntity
                {
                    Rel = [SirenRelations.DatapadFile],
                    Class = ["datapad-file"],
                    Href = file.IsLocked ? null : FilePath(datapad.OpeningId, file.FileId),
                    Properties = SirenJson.ToElement(file)
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = OpeningPath(datapad.OpeningId) }, ReaderLink()],
            Actions = [CloseAction()]
        };

    public SirenEntity<DeletedDatapadItemProperties> Deleted(Guid openingId, Guid itemId) =>
        new()
        {
            Class = ["deleted-datapad-item"],
            Properties = new DeletedDatapadItemProperties(itemId),
            Links = [new SirenLink { Rel = [SirenRelations.OpenedDatapad], Href = OpeningPath(openingId) }]
        };

    public SirenEntity<ClosedDatapadRequestProperties> Closed(ClosedDatapadDeletion closed) =>
        new()
        {
            Class = ["closed-request"],
            Properties = new ClosedDatapadRequestProperties(closed.ItemId is not null, closed.ItemId),
            Links = [ReaderLink()]
        };

    public SirenEntity<OpenedDatapadFileProperties> File(OpenedDatapadFileDetails file) =>
        new()
        {
            Class = ["datapad-file"],
            Properties = new OpenedDatapadFileProperties(file.FileId, file.Title, file.CreatedAtUtc,
                ContentBlockProperties.From(file.BodyBlocks), file.LessProtectedCopy, file.Version),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = FilePath(file.OpeningId, file.FileId) },
                new SirenLink { Rel = [SirenRelations.OpenedDatapad], Href = OpeningPath(file.OpeningId) },
                PlayerMediaLinks.Content(pathBase)
            ],
            Actions =
            [
                new SirenAction
                {
                    Name = "save-to-storage",
                    Href = $"{FilePath(file.OpeningId, file.FileId)}/saved-copies",
                    Method = "POST",
                    Type = JsonType,
                    Title = text.GetLocalizedText("storage.saveToStorage"),
                    Fields =
                    [
                        new SirenField { Name = "requestId", Type = "hidden" },
                        new SirenField { Name = "acceptsLessProtectedCopy", Type = "checkbox" }
                    ]
                },
                .. file.IsReadWrite
                    ? [DeleteAction("delete-datapad-file", FilePath(file.OpeningId, file.FileId), file.Version)]
                    : Array.Empty<SirenAction>(),
                .. file.IsDecodingDue ? [MarkDecodedAction(file)] : Array.Empty<SirenAction>()
            ]
        };

    private SirenAction DeleteAction(string name, string href, long version) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "DELETE",
            Type = JsonType,
            Title = text.GetLocalizedText("datapadReader.delete"),
            Fields =
            [
                new SirenField { Name = "requestId", Type = "hidden" },
                new SirenField { Name = "version", Type = "hidden", Value = SirenJson.ToElement(version) }
            ]
        };

    /// <summary>Settles a delete whose answer never arrived.</summary>
    private SirenAction CloseAction() =>
        new()
        {
            Name = "close-request",
            Href = $"{ReaderPath}/closed-requests",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("common.close"),
            Fields = [new SirenField { Name = "requestId", Type = "hidden" }]
        };

    /// <summary>Offered while the text of a hacked file still has to be shown decoding, once for each character.</summary>
    private SirenAction MarkDecodedAction(OpenedDatapadFileDetails file) =>
        new()
        {
            Name = "mark-decoded",
            Href = $"{FilePath(file.OpeningId, file.FileId)}/decoding",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("datapadReader.markDecoded")
        };

    private string FolderPath(Guid openingId, Guid folderId) => $"{OpeningPath(openingId)}/folders/{folderId:D}";

    private string FilePath(Guid openingId, Guid fileId) => $"{OpeningPath(openingId)}/files/{fileId:D}";

    private SirenLink ReaderLink() => new() { Rel = [SirenRelations.DatapadReader], Href = ReaderPath };
}
