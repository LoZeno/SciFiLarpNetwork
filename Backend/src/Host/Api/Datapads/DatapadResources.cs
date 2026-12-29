using SciFiLarpNetwork.Backend.Api.HackingLog;
using SciFiLarpNetwork.Backend.Api.Media;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <summary>
/// Builds the Siren representations of datapads, their folders and files, and their copies. Write actions are advertised
/// only when <paramref name="canWrite"/> is set; the server still authorizes every request.
/// </summary>
internal sealed class DatapadResources(IApplicationText text, string pathBase, bool canWrite)
{
    private const string JsonType = "application/json";

    private readonly MediaResources _media = new(text, pathBase, canWrite);

    public string DatapadsPath => $"{pathBase}/api/v1/datapads";

    public string DatapadCardsPath => $"{pathBase}/api/v1/datapad-cards";

    public string DatapadPath(Guid datapadId) => $"{DatapadsPath}/{datapadId:D}";

    public string DatapadCopiesPath(Guid datapadId) => $"{DatapadPath(datapadId)}/copies";

    public string FolderPath(Guid datapadId, Guid folderId) => $"{DatapadPath(datapadId)}/folders/{folderId:D}";

    public string FilePath(Guid datapadId, Guid fileId) => $"{DatapadPath(datapadId)}/files/{fileId:D}";

    public string DeletedItemsPath(Guid datapadId) => $"{DatapadPath(datapadId)}/deleted-items";

    public string CopyPath(Guid copyId) => $"{pathBase}/api/v1/datapad-copies/{copyId:D}";

    public SirenEntity<DatapadCollectionProperties> DatapadCollection(DatapadPage page, DatapadQuery query) =>
        new()
        {
            Class = ["datapad-collection"],
            Properties = new DatapadCollectionProperties(
                text.GetLocalizedText("api.datapads"),
                text.GetLocalizedText("api.datapadsDescription"),
                TrimmedSearch(query),
                query.IncludeArchived,
                page.PageNumber,
                page.PageCount,
                page.TotalCount,
                CatalogNames.MaximumLength,
                ItemTexts.MaximumTextLength,
                DatapadAccessCodes.MinimumLength,
                DatapadAccessCodes.MaximumLength,
                ContentTree.MaximumNameLength,
                DatapadTexts.MaximumBodyLength,
                DatapadTexts.MaximumMediaPerFile,
                ContentTree.MaximumNodes,
                IDatapadPrintService.MaxCopiesPerDatapad,
                IDatapadPrintService.MaxCards),
            Entities = [.. page.Items.Select(datapad => ListItem(DatapadPath(datapad.DatapadId), datapad))],
            Links = [.. PageLinks(page, query), new SirenLink { Rel = [SirenRelations.Media], Href = _media.MediaPath }],
            Actions =
            [
                new SirenAction
                {
                    Name = "search-datapads",
                    Href = DatapadsPath,
                    Method = "GET",
                    Title = text.GetLocalizedText("api.searchDatapads"),
                    Fields =
                    [
                        Field("search", "search", "datapads.search", TrimmedSearch(query)),
                        Field("includeArchived", "checkbox", "datapads.includeArchived", query.IncludeArchived)
                    ]
                },
                CardAction("preview-datapad-cards", "preview", "api.previewDatapadCards",
                [
                    Field("datapadIds", "hidden", "datapads.datapads", Array.Empty<Guid>()),
                    Field("copiesPerDatapad", "number", "datapads.copiesPerDatapad", 1)
                ]),
                .. canWrite
                    ? (SirenAction[])
                    [
                        new SirenAction
                        {
                            Name = "create-datapad",
                            Href = DatapadsPath,
                            Method = "POST",
                            Type = JsonType,
                            Title = text.GetLocalizedText("api.createDatapad"),
                            Fields = [Field("datapadId", "hidden", "datapads.id", (Guid?)null), .. DatapadFields(null)]
                        },
                        CardAction("print-datapad-cards", "print", "api.printDatapadCards",
                        [
                            Field("printId", "hidden", "datapads.printId", (Guid?)null),
                            Field("datapadIds", "hidden", "datapads.datapads", Array.Empty<Guid>()),
                            Field("copiesPerDatapad", "number", "datapads.copiesPerDatapad", 1)
                        ]),
                        CardAction("reprint-datapad-cards", "reprint", "api.reprintDatapadCards",
                            [Field("copyIds", "hidden", "datapads.copies", Array.Empty<Guid>())]),
                        CardAction("reprint-datapad-print", "reprint-print", "api.reprintDatapadPrint",
                            [Field("printId", "hidden", "datapads.printId", (Guid?)null)])
                    ]
                    : []
            ]
        };

    public SirenEntity<DatapadDetails> Datapad(DatapadDetails datapad)
    {
        var path = DatapadPath(datapad.DatapadId);
        return new SirenEntity<DatapadDetails>
        {
            Class = ["datapad"],
            Properties = datapad,
            Entities =
            [
                .. datapad.Folders.Select(folder => FolderEntity(datapad.DatapadId, folder)),
                .. datapad.Files.Select(file => FileEntity(datapad.DatapadId, file))
            ],
            Links =
            [
                Self(path),
                new SirenLink { Rel = ["collection"], Href = DatapadsPath },
                new SirenLink
                {
                    Rel = [SirenRelations.DatapadCopies],
                    Href = DatapadCopiesPath(datapad.DatapadId),
                    Title = text.GetLocalizedText("api.datapadCopies")
                },
                new SirenLink
                {
                    Rel = [SirenRelations.DeletedDatapadItems],
                    Href = DeletedItemsPath(datapad.DatapadId),
                    Title = text.GetLocalizedText("api.deletedDatapadItems")
                },
                new SirenLink { Rel = [SirenRelations.Media], Href = _media.MediaPath },
                new SirenLink
                {
                    Rel = [SirenRelations.HackingLog],
                    Href = new HackingLogResources(text, pathBase).DatapadHref(datapad.DatapadId),
                    Title = text.GetLocalizedText("api.hackingLog")
                }
            ],
            Actions = canWrite ? DatapadActions(datapad) : null
        };
    }

    public SirenEntity<DatapadFileDetails> File(DatapadFileDetails file)
    {
        var path = FilePath(file.DatapadId, file.File.FileId);
        return new SirenEntity<DatapadFileDetails>
        {
            Class = ["datapad-file"],
            Properties = file,
            Entities = [.. file.Media.Select(_media.MediaEntity)],
            Links =
            [
                Self(path),
                new SirenLink { Rel = ["up"], Href = DatapadPath(file.DatapadId) },
                new SirenLink { Rel = [SirenRelations.Media], Href = _media.MediaPath }
            ],
            Actions = canWrite ? FileActions(file.DatapadId, file.File, file.Body) : null
        };
    }

    public SirenEntity<DeletedDatapadItemsProperties> DeletedItems(DeletedDatapadItems deleted) =>
        new()
        {
            Class = ["deleted-datapad-items"],
            Properties = new DeletedDatapadItemsProperties(
                text.GetLocalizedText("api.deletedDatapadItems"), deleted.DatapadId, deleted.Items.Count),
            Entities = [.. deleted.Items.Select(item => DeletedItemEntity(deleted.DatapadId, item))],
            Links =
            [
                Self(DeletedItemsPath(deleted.DatapadId)),
                new SirenLink { Rel = ["up"], Href = DatapadPath(deleted.DatapadId) }
            ]
        };

    public SirenEntity<DatapadCopyCollectionProperties> CopyCollection(Guid datapadId, IReadOnlyList<DatapadCopySummary> copies) =>
        new()
        {
            Class = ["datapad-copy-collection"],
            Properties = new DatapadCopyCollectionProperties(text.GetLocalizedText("api.datapadCopies"), datapadId, copies.Count),
            Entities = [.. copies.Select(CopyEntity)],
            Links = [Self(DatapadCopiesPath(datapadId)), new SirenLink { Rel = ["up"], Href = DatapadPath(datapadId) }]
        };

    public SirenEntity<DatapadCopySummary> Copy(DatapadCopySummary copy) =>
        new()
        {
            Class = ["datapad-copy"],
            Properties = copy,
            Links = [Self(CopyPath(copy.CopyId)), new SirenLink { Rel = ["up"], Href = DatapadCopiesPath(copy.DatapadId) }],
            Actions = canWrite ? [CopyAction(copy)] : null
        };

    private SirenAction[] DatapadActions(DatapadDetails datapad)
    {
        var path = DatapadPath(datapad.DatapadId);
        return
        [
            new SirenAction
            {
                Name = "update-datapad",
                Href = path,
                Method = "PUT",
                Type = JsonType,
                Title = text.GetLocalizedText("api.updateDatapad"),
                Fields = [VersionField(datapad.Version), .. DatapadFields(datapad)]
            },
            datapad.IsArchived
                ? PostAction("unarchive-datapad", $"{path}/unarchive", "api.unarchiveDatapad")
                : PostAction("archive-datapad", $"{path}/archive", "api.archiveDatapad"),
            new SirenAction
            {
                Name = "add-datapad-folder",
                Href = $"{path}/folders",
                Method = "POST",
                Type = JsonType,
                Title = text.GetLocalizedText("api.addDatapadFolder"),
                Fields = [Field("folderId", "hidden", "datapads.id", (Guid?)null), .. FolderFields(null)]
            },
            new SirenAction
            {
                Name = "add-datapad-file",
                Href = $"{path}/files",
                Method = "POST",
                Type = JsonType,
                Title = text.GetLocalizedText("api.addDatapadFile"),
                Fields = [Field("fileId", "hidden", "datapads.id", (Guid?)null), .. FileFields(null, null)]
            }
        ];
    }

    private SirenSubEntity FolderEntity(Guid datapadId, DatapadFolderSummary folder)
    {
        var path = FolderPath(datapadId, folder.FolderId);
        return new SirenSubEntity
        {
            Rel = [SirenRelations.DatapadFolder],
            Class = ["datapad-folder"],
            Properties = SirenJson.ToElement(folder),
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "edit-datapad-folder",
                        Href = path,
                        Method = "PUT",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.editDatapadFolder"),
                        Fields = [VersionField(folder.Version), .. FolderFields(folder)]
                    },
                    RemoveAction("remove-datapad-folder", path, "api.removeDatapadFolder", folder.Version)
                ]
                : null
        };
    }

    private SirenSubEntity FileEntity(Guid datapadId, DatapadFileSummary file) =>
        new()
        {
            Rel = [SirenRelations.DatapadFile],
            Class = ["datapad-file"],
            Href = FilePath(datapadId, file.FileId),
            Properties = SirenJson.ToElement(file)
        };

    /// <summary>
    /// The edit action carries the body, which only the file resource holds; the tree lists files without bodies.
    /// </summary>
    private SirenAction[] FileActions(Guid datapadId, DatapadFileSummary file, string body)
    {
        var path = FilePath(datapadId, file.FileId);
        return
        [
            new SirenAction
            {
                Name = "edit-datapad-file",
                Href = path,
                Method = "PUT",
                Type = JsonType,
                Title = text.GetLocalizedText("api.editDatapadFile"),
                Fields = [VersionField(file.Version), .. FileFields(file, body)]
            },
            RemoveAction("remove-datapad-file", path, "api.removeDatapadFile", file.Version)
        ];
    }

    private SirenSubEntity DeletedItemEntity(Guid datapadId, DeletedDatapadItem item) =>
        new()
        {
            Rel = ["item"],
            Class = ["deleted-datapad-item"],
            Properties = SirenJson.ToElement(item),
            Actions = canWrite
                ?
                [
                    new SirenAction
                    {
                        Name = "restore-datapad-item",
                        Href = $"{DeletedItemsPath(datapadId)}/{item.ItemId:D}/restore",
                        Method = "POST",
                        Type = JsonType,
                        Title = text.GetLocalizedText("api.restoreDatapadItem"),
                        Fields =
                        [
                            VersionField(item.Version),
                            Field("confirmedLevel", "hidden", "datapads.encryptionLevel", (int?)null)
                        ]
                    }
                ]
                : null
        };

    private SirenSubEntity CopyEntity(DatapadCopySummary copy) =>
        new()
        {
            Rel = ["item"],
            Class = ["datapad-copy"],
            Href = CopyPath(copy.CopyId),
            Properties = SirenJson.ToElement(copy),
            Actions = canWrite ? [CopyAction(copy)] : null
        };

    private SirenAction CopyAction(DatapadCopySummary copy) =>
        copy.IsActive
            ? PostAction("deactivate-datapad-copy", $"{CopyPath(copy.CopyId)}/deactivate", "api.deactivateDatapadCopy")
            : PostAction("reactivate-datapad-copy", $"{CopyPath(copy.CopyId)}/reactivate", "api.reactivateDatapadCopy");

    private SirenLink[] PageLinks(DatapadPage page, DatapadQuery query)
    {
        var links = new List<SirenLink>
        {
            Self(PageHref(query with { PageNumber = page.PageNumber })),
            new() { Rel = [SirenRelations.First], Href = PageHref(query with { PageNumber = 1 }) },
            new() { Rel = [SirenRelations.Last], Href = PageHref(query with { PageNumber = page.PageCount }) },
            new() { Rel = [SirenRelations.WithArchived], Href = PageHref(query with { IncludeArchived = true, PageNumber = 1 }) },
            new() { Rel = [SirenRelations.WithoutArchived], Href = PageHref(query with { IncludeArchived = false, PageNumber = 1 }) }
        };
        if (page.PageNumber > 1)
        {
            links.Add(new SirenLink
            {
                Rel = [SirenRelations.Previous],
                Href = PageHref(query with { PageNumber = page.PageNumber - 1 })
            });
        }

        if (page.PageNumber < page.PageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(query with { PageNumber = page.PageNumber + 1 }) });
        }

        return [.. links];
    }

    private string PageHref(DatapadQuery query)
    {
        var parameters = new List<string>();
        if (TrimmedSearch(query) is { } search)
        {
            parameters.Add($"search={Uri.EscapeDataString(search)}");
        }

        if (query.IncludeArchived)
        {
            parameters.Add("includeArchived=true");
        }

        if (query.PageNumber > 1)
        {
            parameters.Add($"page={query.PageNumber}");
        }

        return parameters.Count == 0 ? DatapadsPath : $"{DatapadsPath}?{string.Join('&', parameters)}";
    }

    private static string? TrimmedSearch(DatapadQuery query) =>
        string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();

    private static SirenSubEntity ListItem(string href, DatapadSummary properties) =>
        new() { Rel = ["item"], Class = ["datapad"], Href = href, Properties = SirenJson.ToElement(properties) };

    private static SirenLink Self(string href) => new() { Rel = ["self"], Href = href };

    private SirenAction PostAction(string name, string href, string titleKey) =>
        new() { Name = name, Href = href, Method = "POST", Type = JsonType, Title = text.GetLocalizedText(titleKey) };

    private SirenAction RemoveAction(string name, string href, string titleKey, long version) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "DELETE",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = [VersionField(version)]
        };

    private SirenAction CardAction(string name, string pathSuffix, string titleKey, SirenField[] fields) =>
        new()
        {
            Name = name,
            Href = $"{DatapadCardsPath}/{pathSuffix}",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = fields
        };

    private SirenField VersionField(long version) =>
        new()
        {
            Name = "version",
            Type = "hidden",
            Value = SirenJson.ToElement(version),
            Title = text.GetLocalizedText("datapads.version")
        };

    private SirenField[] DatapadFields(DatapadDetails? datapad) =>
    [
        Field("name", "text", "datapads.name", datapad?.Name),
        Field("description", "textarea", "datapads.description", datapad?.Description),
        Field("accessCode", "text", "datapads.accessCode", datapad?.AccessCode),
        Field("hackingDifficulty", "number", "datapads.hackingDifficulty", datapad?.HackingDifficulty ?? 0),
        Field("isReadWrite", "checkbox", "datapads.readWrite", datapad?.IsReadWrite ?? false)
    ];

    private SirenField[] FolderFields(DatapadFolderSummary? folder) =>
    [
        Field("parentFolderId", "text", "datapads.parentFolder", folder?.ParentFolderId),
        Field("name", "text", "datapads.folderName", folder?.Name),
        Field("encryptionLevel", "number", "datapads.encryptionLevel", folder?.EncryptionLevel ?? 0)
    ];

    private SirenField[] FileFields(DatapadFileSummary? file, string? body) =>
    [
        Field("parentFolderId", "text", "datapads.parentFolder", file?.ParentFolderId),
        Field("title", "text", "datapads.fileTitle", file?.Title),
        Field("body", "textarea", "datapads.body", body),
        Field("encryptionLevel", "number", "datapads.encryptionLevel", file?.EncryptionLevel ?? 0)
    ];

    private SirenField Field<T>(string name, string type, string titleKey, T? value) =>
        new()
        {
            Name = name,
            Type = type,
            Title = text.GetLocalizedText(titleKey),
            Value = value is null ? null : SirenJson.ToElement(value)
        };
}
