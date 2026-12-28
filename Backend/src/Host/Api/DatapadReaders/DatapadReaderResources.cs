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
            Properties = new OpenedDatapadProperties(datapad.OpeningId, datapad.Name, datapad.IsProtected),
            Entities =
            [
                .. datapad.Folders.Select(folder => new SirenSubEntity
                {
                    Rel = [SirenRelations.DatapadFolder],
                    Class = ["datapad-folder"],
                    Properties = SirenJson.ToElement(folder)
                }),
                .. datapad.Files.Select(file => new SirenSubEntity
                {
                    Rel = [SirenRelations.DatapadFile],
                    Class = ["datapad-file"],
                    Href = file.IsLocked ? null : FilePath(datapad.OpeningId, file.FileId),
                    Properties = SirenJson.ToElement(file)
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = OpeningPath(datapad.OpeningId) }, ReaderLink()]
        };

    public SirenEntity<OpenedDatapadFileProperties> File(OpenedDatapadFileDetails file) =>
        new()
        {
            Class = ["datapad-file"],
            Properties = new OpenedDatapadFileProperties(file.FileId, file.Title, file.CreatedAtUtc,
                ContentBlockProperties.From(file.BodyBlocks), file.IsHacked),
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
                    Fields = [new SirenField { Name = "requestId", Type = "hidden" }]
                },
                .. file.IsDecodingDue ? [MarkDecodedAction(file)] : Array.Empty<SirenAction>()
            ]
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

    private string FilePath(Guid openingId, Guid fileId) => $"{OpeningPath(openingId)}/files/{fileId:D}";

    private SirenLink ReaderLink() => new() { Rel = [SirenRelations.DatapadReader], Href = ReaderPath };
}
