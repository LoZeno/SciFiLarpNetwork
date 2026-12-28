using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Tests.ViewModels.HackingLog;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;

/// <summary>
/// In-memory datapads that answer with the same Siren shape, links and actions as the backend. Pages hold two datapads
/// so paging is easy to reach. Each folder or file added gets a creation time one minute after the one before.
/// </summary>
internal sealed class FakeDatapadApi : IManagementApiClient
{
    public const string DatapadsHref = "/api/v1/datapads";
    private const string CardsHref = "/api/v1/datapad-cards";
    private const string CopiesHref = "/api/v1/datapad-copies";
    private const string MediaHref = "/api/v1/media";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset FirstCreation = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
    private int _created;

    public bool CanWrite { get; init; } = true;

    /// <summary>The hacking log the datapads link to; without it no log is advertised.</summary>
    public FakeHackingLogApi? HackingLog { get; init; }

    public List<FakeDatapad> Datapads { get; } = [];

    public List<FakeDatapadCopy> Copies { get; } = [];

    public List<Submission> Submissions { get; } = [];

    public List<string> Requests { get; } = [];

    /// <summary>One-shot failures for the next submission of the named action.</summary>
    public Dictionary<string, Exception> SubmitFailures { get; } = [];

    /// <summary>When set, every load fails with it.</summary>
    public Exception? LoadFailure { get; set; }

    /// <summary>Runs before the named action is applied, to change the data as another administrator would.</summary>
    public Dictionary<string, Action> BeforeSubmit { get; } = [];

    public FakeDatapad AddDatapad(string name, bool isArchived = false, int hackingDifficulty = 0)
    {
        var datapad = new FakeDatapad(Guid.NewGuid(), name) { IsArchived = isArchived, HackingDifficulty = hackingDifficulty };
        Datapads.Add(datapad);
        return datapad;
    }

    public FakeDatapadFolder AddFolder(FakeDatapad datapad, string name, FakeDatapadFolder? parent = null, int encryptionLevel = 0)
    {
        var folder = new FakeDatapadFolder(Guid.NewGuid(), parent?.Id, name, NextCreation()) { EncryptionLevel = encryptionLevel };
        datapad.Folders.Add(folder);
        return folder;
    }

    public FakeDatapadFile AddFile(FakeDatapad datapad, string title, FakeDatapadFolder? parent = null, string body = "",
        int encryptionLevel = 0)
    {
        var file = new FakeDatapadFile(Guid.NewGuid(), parent?.Id, title, NextCreation())
        {
            Body = body,
            EncryptionLevel = encryptionLevel
        };
        datapad.Files.Add(file);
        return file;
    }

    /// <summary>A file deleted by a player; its levels say whether a restore would lower its protection.</summary>
    public FakeDeletedDatapadItem AddDeletedFile(FakeDatapad datapad, string title, FakeDatapadFolder? parent = null, int deletedLevel = 0,
        int restoredLevel = 0)
    {
        var file = new FakeDeletedDatapadItem(Guid.NewGuid(), parent?.Id, title, NextCreation(), isFolder: false)
        {
            DeletedByCharacter = "Kira",
            DeletedEffectiveLevel = deletedLevel,
            RestoredEffectiveLevel = restoredLevel
        };
        datapad.Deleted.Add(file);
        return file;
    }

    public FakeDatapadCopy AddCopy(FakeDatapad datapad, bool isActive = true, Guid? printId = null)
    {
        var copy = new FakeDatapadCopy(Guid.NewGuid(), datapad.Id, printId ?? Guid.NewGuid()) { IsActive = isActive };
        Copies.Add(copy);
        return copy;
    }

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        if (LoadFailure is { } failure)
        {
            return Task.FromException<SirenEntity>(failure);
        }

        Requests.Add(href);
        if (HackingLog is { } log && !href.StartsWith(DatapadsHref, StringComparison.Ordinal))
        {
            return log.GetResourceAsync(apiBaseUrl, href, locale, cancellationToken);
        }

        var parts = href.Split('?');
        var query = parts.Length > 1
            ? parts[1].Split('&').Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]))
            : [];
        var segments = parts[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
        return Task.FromResult(segments switch
        {
            ["api", "v1", "datapads"] => DatapadCollection(query),
            ["api", "v1", "datapads", var id] => DatapadEntity(FindDatapad(id)),
            ["api", "v1", "datapads", var id, "copies"] => CopyCollection(FindDatapad(id)),
            ["api", "v1", "datapads", var id, "deleted-items"] => DeletedCollection(FindDatapad(id)),
            ["api", "v1", "datapads", var id, "files", var fileId] => FileEntity(FindDatapad(id), FindFile(FindDatapad(id), fileId)),
            _ => throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound)
        });
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType, string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body.GetRawText()));
        if (SubmitFailures.Remove(action.Name, out var failure))
        {
            return Task.FromException<byte[]>(failure);
        }

        if (action.Name == "print-datapad-cards" && Copies.All(copy => copy.PrintId != body.GetProperty("printId").GetGuid()))
        {
            var printId = body.GetProperty("printId").GetGuid();
            var copies = body.GetProperty("copiesPerDatapad").GetInt32();
            foreach (var datapadId in body.GetProperty("datapadIds").EnumerateArray().Select(id => id.GetGuid()))
            {
                for (var index = 0; index < copies; index++)
                {
                    AddCopy(Datapads.Single(datapad => datapad.Id == datapadId), printId: printId);
                }
            }
        }

        return Task.FromResult<byte[]>([0x25, 0x50, 0x44, 0x46]);
    }

    public Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default)
    {
        Submissions.Add(new Submission(action.Name, body?.GetRawText()));
        if (SubmitFailures.Remove(action.Name, out var failure))
        {
            return Task.FromException<SirenEntity>(failure);
        }

        if (BeforeSubmit.Remove(action.Name, out var change))
        {
            change();
        }

        try
        {
            return Task.FromResult(Apply(action, body));
        }
        catch (ManagementApiException refused)
        {
            return Task.FromException<SirenEntity>(refused);
        }
    }

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [
                new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.Datapads], Href = DatapadsHref, Title = "Datapads" },
                .. HackingLog is null
                    ? Array.Empty<SirenLink>()
                    : [new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.HackingLog], Href = FakeHackingLogApi.LogHref, Title = "Hacking log" }]
            ]));

    private DateTimeOffset NextCreation() => FirstCreation.AddMinutes(_created++);

    private SirenEntity Apply(SirenAction action, JsonElement? body)
    {
        var segments = action.Href.Split('/', StringSplitOptions.RemoveEmptyEntries);
        switch (action.Name)
        {
            case "create-datapad":
                var id = body!.Value.GetProperty("datapadId").GetGuid();
                if (Datapads.Any(datapad => datapad.Id == id))
                {
                    throw new ManagementApiException("errors.datapadIdInUse", HttpStatusCode.Conflict);
                }

                var created = new FakeDatapad(id, string.Empty);
                ApplyDetails(created, body.Value);
                Datapads.Add(created);
                return DatapadEntity(created);
            case "update-datapad":
                var updated = FindDatapad(segments[3]);
                RequireVersion(body!.Value, updated.Version);
                ApplyDetails(updated, body.Value);
                updated.Version++;
                return DatapadEntity(updated);
            case "archive-datapad" or "unarchive-datapad":
                var toggled = FindDatapad(segments[3]);
                toggled.IsArchived = action.Name == "archive-datapad";
                toggled.Version++;
                return DatapadEntity(toggled);
            case "add-datapad-folder":
                var withFolder = FindDatapad(segments[3]);
                withFolder.Folders.Add(new FakeDatapadFolder(body!.Value.GetProperty("folderId").GetGuid(), ParentOf(body.Value),
                    body.Value.GetProperty("name").GetString()!, NextCreation())
                {
                    EncryptionLevel = body.Value.GetProperty("encryptionLevel").GetInt32()
                });
                return DatapadEntity(withFolder);
            case "edit-datapad-folder":
                var folderOwner = FindDatapad(segments[3]);
                var folder = FindFolder(folderOwner, segments[5]);
                RequireVersion(body!.Value, folder.Version);
                folder.ParentId = ParentOf(body.Value);
                folder.Name = body.Value.GetProperty("name").GetString()!;
                folder.EncryptionLevel = body.Value.GetProperty("encryptionLevel").GetInt32();
                folder.Version++;
                return DatapadEntity(folderOwner);
            case "remove-datapad-folder":
                var emptied = FindDatapad(segments[3]);
                var removed = FindFolder(emptied, segments[5]);
                RequireVersion(body!.Value, removed.Version);
                if (emptied.Folders.Any(candidate => candidate.ParentId == removed.Id) || emptied.Files.Any(file => file.ParentId == removed.Id))
                {
                    throw new ManagementApiException("errors.datapadFolderNotEmpty", HttpStatusCode.Conflict);
                }

                emptied.Folders.Remove(removed);
                return DatapadEntity(emptied);
            case "add-datapad-file":
                var withFile = FindDatapad(segments[3]);
                withFile.Files.Add(new FakeDatapadFile(body!.Value.GetProperty("fileId").GetGuid(), ParentOf(body.Value),
                    body.Value.GetProperty("title").GetString()!, NextCreation())
                {
                    Body = body.Value.GetProperty("body").GetString()!,
                    EncryptionLevel = body.Value.GetProperty("encryptionLevel").GetInt32()
                });
                return DatapadEntity(withFile);
            case "edit-datapad-file":
                var fileOwner = FindDatapad(segments[3]);
                var file = FindFile(fileOwner, segments[5]);
                RequireVersion(body!.Value, file.Version);
                file.ParentId = ParentOf(body.Value);
                file.Title = body.Value.GetProperty("title").GetString()!;
                file.Body = body.Value.GetProperty("body").GetString()!;
                file.EncryptionLevel = body.Value.GetProperty("encryptionLevel").GetInt32();
                file.Version++;
                return DatapadEntity(fileOwner);
            case "remove-datapad-file":
                var fileRemovedFrom = FindDatapad(segments[3]);
                var removedFile = FindFile(fileRemovedFrom, segments[5]);
                RequireVersion(body!.Value, removedFile.Version);
                fileRemovedFrom.Files.Remove(removedFile);
                return DatapadEntity(fileRemovedFrom);
            case "restore-datapad-item":
                var restoredTo = FindDatapad(segments[3]);
                var deleted = restoredTo.Deleted.SingleOrDefault(item => item.Id == Guid.Parse(segments[5]))
                              ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);
                RequireVersion(body!.Value, deleted.Version);
                var confirmed = body.Value.GetProperty("confirmedLevel");
                if (deleted.RestoredEffectiveLevel < deleted.DeletedEffectiveLevel
                    && (confirmed.ValueKind != JsonValueKind.Number || confirmed.GetInt32() != deleted.RestoredEffectiveLevel))
                {
                    throw new ManagementApiException("errors.datapadRestoreLowersLevel", HttpStatusCode.Conflict);
                }

                restoredTo.Deleted.Remove(deleted);
                restoredTo.Files.Add(new FakeDatapadFile(deleted.Id, deleted.ParentId, deleted.Name, deleted.CreatedAtUtc));
                return DatapadEntity(restoredTo);
            case "deactivate-datapad-copy" or "reactivate-datapad-copy":
                var copy = Copies.Single(candidate => candidate.Id == Guid.Parse(segments[3]));
                copy.IsActive = action.Name == "reactivate-datapad-copy";
                return new SirenEntity { Class = ["datapad-copy"], Properties = CopyProperties(copy) };
            default:
                throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);
        }
    }

    private static Guid? ParentOf(JsonElement body) =>
        body.TryGetProperty("parentFolderId", out var parent) && parent.ValueKind == JsonValueKind.String ? parent.GetGuid() : null;

    private static void ApplyDetails(FakeDatapad datapad, JsonElement body)
    {
        datapad.Name = body.GetProperty("name").GetString()!;
        datapad.Description = body.TryGetProperty("description", out var description) ? description.GetString() : null;
        var code = body.TryGetProperty("accessCode", out var accessCode) ? accessCode.GetString() : null;
        datapad.AccessCode = string.IsNullOrWhiteSpace(code) ? "CHOSEN42" : code.ToUpperInvariant();
        datapad.HackingDifficulty = body.GetProperty("hackingDifficulty").GetInt32();
        datapad.IsReadWrite = body.GetProperty("isReadWrite").GetBoolean();
    }

    private static void RequireVersion(JsonElement body, long version)
    {
        if (body.GetProperty("version").GetInt64() != version)
        {
            throw new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);
        }
    }

    private FakeDatapad FindDatapad(string id) =>
        Datapads.SingleOrDefault(datapad => datapad.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private static FakeDatapadFolder FindFolder(FakeDatapad datapad, string id) =>
        datapad.Folders.SingleOrDefault(folder => folder.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private static FakeDatapadFile FindFile(FakeDatapad datapad, string id) =>
        datapad.Files.SingleOrDefault(file => file.Id == Guid.Parse(id))
        ?? throw new ManagementApiException("errors.notFound", HttpStatusCode.NotFound);

    private SirenEntity DatapadCollection(Dictionary<string, string> query)
    {
        var page = query.TryGetValue("page", out var number) ? int.Parse(number, CultureInfo.InvariantCulture) : 1;
        var matching = Datapads
            .Where(datapad => query.ContainsKey("includeArchived") || !datapad.IsArchived)
            .Where(datapad => !query.TryGetValue("search", out var search) || datapad.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(datapad => datapad.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        const int pageSize = 2;
        var pageCount = Math.Max(1, (matching.Length + pageSize - 1) / pageSize);
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = PageHref(query, page) },
            new() { Rel = [SirenRelations.Media], Href = MediaHref }
        };
        if (page < pageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = PageHref(query, page + 1) });
        }

        if (page > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = PageHref(query, page - 1) });
        }

        var actions = new List<SirenAction>
        {
            new()
            {
                Name = "search-datapads",
                Href = DatapadsHref,
                Method = "GET",
                Fields = [new SirenField { Name = "search" }, new SirenField { Name = "includeArchived" }]
            },
            Action("preview-datapad-cards", $"{CardsHref}/preview", "POST")
        };
        if (CanWrite)
        {
            actions.Add(Action("create-datapad", DatapadsHref, "POST"));
            actions.Add(Action("print-datapad-cards", $"{CardsHref}/print", "POST"));
            actions.Add(Action("reprint-datapad-cards", $"{CardsHref}/reprint", "POST"));
            actions.Add(Action("reprint-datapad-print", $"{CardsHref}/reprint-print", "POST"));
        }

        return new SirenEntity
        {
            Class = ["datapad-collection"],
            Properties = Json(new
            {
                title = "Datapads",
                description = "Datapads",
                search = query.GetValueOrDefault("search"),
                includesArchived = query.ContainsKey("includeArchived"),
                pageNumber = page,
                pageCount,
                totalCount = matching.Length,
                maximumNameLength = 64,
                maximumTextLength = 4000,
                minimumAccessCodeLength = 4,
                maximumAccessCodeLength = 16,
                maximumFolderNameLength = 64,
                maximumBodyLength = 20000,
                maximumMediaPerFile = 10,
                maximumItems = 200,
                maximumCopiesPerDatapad = 50,
                maximumCards = 200
            }),
            Entities =
            [
                .. matching.Skip((page - 1) * pageSize).Take(pageSize).Select(datapad => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["datapad"],
                    Href = DatapadHref(datapad),
                    Properties = Json(new
                    {
                        datapadId = datapad.Id,
                        name = datapad.Name,
                        accessCode = datapad.AccessCode,
                        hackingDifficulty = datapad.HackingDifficulty,
                        isArchived = datapad.IsArchived
                    })
                })
            ],
            Links = links,
            Actions = actions
        };
    }

    private static string PageHref(Dictionary<string, string> query, int page)
    {
        var parameters = query.Where(pair => pair.Key != "page").Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value)}").ToList();
        if (page > 1)
        {
            parameters.Add($"page={page}");
        }

        return parameters.Count == 0 ? DatapadsHref : $"{DatapadsHref}?{string.Join('&', parameters)}";
    }

    private SirenEntity DeletedCollection(FakeDatapad datapad) =>
        new()
        {
            Class = ["deleted-datapad-items"],
            Properties = Json(new { datapadId = datapad.Id }),
            Entities =
            [
                .. datapad.Deleted.Select(item => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["deleted-datapad-item"],
                    Properties = Json(new
                    {
                        itemId = item.Id,
                        isFolder = item.IsFolder,
                        parentFolderId = item.ParentId,
                        name = item.Name,
                        encryptionLevel = item.EncryptionLevel,
                        deletedEffectiveLevel = item.DeletedEffectiveLevel,
                        restoredEffectiveLevel = item.RestoredEffectiveLevel,
                        createdAtUtc = item.CreatedAtUtc,
                        deletedAtUtc = item.DeletedAtUtc,
                        deletedByCharacter = item.DeletedByCharacter,
                        deletedByAdministrator = item.DeletedByAdministrator,
                        version = item.Version
                    }),
                    Actions = CanWrite
                        ? [Action("restore-datapad-item", $"{DatapadHref(datapad)}/deleted-items/{item.Id:D}/restore", "POST")]
                        : null
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = $"{DatapadHref(datapad)}/deleted-items" }]
        };

    private SirenEntity DatapadEntity(FakeDatapad datapad)
    {
        var href = DatapadHref(datapad);
        return new SirenEntity
        {
            Class = ["datapad"],
            Properties = DatapadProperties(datapad),
            Entities =
            [
                .. datapad.Folders.Select(folder => new SirenSubEntity
                {
                    Rel = [SirenRelations.DatapadFolder],
                    Class = ["datapad-folder"],
                    Properties = FolderProperties(datapad, folder),
                    Actions = CanWrite
                        ?
                        [
                            Action("edit-datapad-folder", $"{href}/folders/{folder.Id:D}", "PUT"),
                            Action("remove-datapad-folder", $"{href}/folders/{folder.Id:D}", "DELETE")
                        ]
                        : null
                }),
                .. datapad.Files.Select(file => new SirenSubEntity
                {
                    Rel = [SirenRelations.DatapadFile],
                    Class = ["datapad-file"],
                    Href = $"{href}/files/{file.Id:D}",
                    Properties = FileProperties(datapad, file)
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = href },
                new SirenLink { Rel = [SirenRelations.DatapadCopies], Href = $"{href}/copies" },
                new SirenLink { Rel = [SirenRelations.DeletedDatapadItems], Href = $"{href}/deleted-items" },
                new SirenLink { Rel = [SirenRelations.Media], Href = MediaHref },
                new SirenLink
                {
                    Rel = [SirenRelations.HackingLog],
                    Href = $"{FakeHackingLogApi.LogHref}?allEvents=true&datapadId={datapad.Id:D}"
                }
            ],
            Actions = CanWrite
                ?
                [
                    Action("update-datapad", href, "PUT"),
                    Action(datapad.IsArchived ? "unarchive-datapad" : "archive-datapad",
                        $"{href}/{(datapad.IsArchived ? "unarchive" : "archive")}", "POST"),
                    Action("add-datapad-folder", $"{href}/folders", "POST"),
                    Action("add-datapad-file", $"{href}/files", "POST")
                ]
                : null
        };
    }

    private SirenEntity FileEntity(FakeDatapad datapad, FakeDatapadFile file)
    {
        var href = $"{DatapadHref(datapad)}/files/{file.Id:D}";
        return new SirenEntity
        {
            Class = ["datapad-file"],
            Properties = Json(new { datapadId = datapad.Id, file = FileProperties(datapad, file), body = file.Body, media = Array.Empty<object>() }),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = href },
                new SirenLink { Rel = ["up"], Href = DatapadHref(datapad) },
                new SirenLink { Rel = [SirenRelations.Media], Href = MediaHref }
            ],
            Actions = CanWrite
                ?
                [
                    Action("edit-datapad-file", href, "PUT"),
                    Action("remove-datapad-file", href, "DELETE")
                ]
                : null
        };
    }

    private SirenEntity CopyCollection(FakeDatapad datapad) =>
        new()
        {
            Class = ["datapad-copy-collection"],
            Properties = Json(new { title = "Copies", datapadId = datapad.Id, copyCount = Copies.Count(copy => copy.DatapadId == datapad.Id) }),
            Entities =
            [
                .. Copies.Where(copy => copy.DatapadId == datapad.Id)
                    .OrderByDescending(copy => Copies.FindIndex(candidate => candidate.PrintId == copy.PrintId))
                    .Select(copy => new SirenSubEntity
                    {
                        Rel = ["item"],
                        Href = $"{CopiesHref}/{copy.Id:D}",
                        Properties = CopyProperties(copy),
                        Actions = CanWrite
                            ?
                            [
                                copy.IsActive
                                    ? Action("deactivate-datapad-copy", $"{CopiesHref}/{copy.Id:D}/deactivate", "POST")
                                    : Action("reactivate-datapad-copy", $"{CopiesHref}/{copy.Id:D}/reactivate", "POST")
                            ]
                            : null
                    })
            ]
        };

    private static JsonElement DatapadProperties(FakeDatapad datapad) =>
        Json(new
        {
            datapadId = datapad.Id,
            name = datapad.Name,
            description = datapad.Description,
            isReadWrite = datapad.IsReadWrite,
            accessCode = datapad.AccessCode,
            hackingDifficulty = datapad.HackingDifficulty,
            isArchived = datapad.IsArchived,
            folders = datapad.Folders.Select(folder => FolderProperties(datapad, folder)).ToArray(),
            files = datapad.Files.Select(file => FileProperties(datapad, file)).ToArray(),
            version = datapad.Version
        });

    private static JsonElement FolderProperties(FakeDatapad datapad, FakeDatapadFolder folder)
    {
        var inherited = InheritedLevel(datapad, folder.ParentId);
        return Json(new
        {
            folderId = folder.Id,
            parentFolderId = folder.ParentId,
            name = folder.Name,
            encryptionLevel = folder.EncryptionLevel,
            inheritedLevel = inherited,
            isGate = folder.EncryptionLevel > inherited,
            createdAtUtc = folder.CreatedAtUtc,
            version = folder.Version
        });
    }

    private static JsonElement FileProperties(FakeDatapad datapad, FakeDatapadFile file)
    {
        var inherited = InheritedLevel(datapad, file.ParentId);
        return Json(new
        {
            fileId = file.Id,
            parentFolderId = file.ParentId,
            title = file.Title,
            encryptionLevel = file.EncryptionLevel,
            inheritedLevel = inherited,
            isGate = file.EncryptionLevel > inherited,
            createdAtUtc = file.CreatedAtUtc,
            version = file.Version
        });
    }

    /// <summary>The level the folders above open at: the highest level on the way down, starting at the datapad's.</summary>
    private static int InheritedLevel(FakeDatapad datapad, Guid? parentId)
    {
        var level = datapad.HackingDifficulty;
        while (parentId is { } id && datapad.Folders.SingleOrDefault(folder => folder.Id == id) is { } parent)
        {
            level = Math.Max(level, parent.EncryptionLevel);
            parentId = parent.ParentId;
        }

        return level;
    }

    private static JsonElement CopyProperties(FakeDatapadCopy copy) =>
        Json(new
        {
            copyId = copy.Id,
            qrCode = copy.Id.ToString("N"),
            datapadId = copy.DatapadId,
            printId = copy.PrintId,
            printedAtUtc = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero),
            printedBy = "operator",
            isActive = copy.IsActive,
            changedAtUtc = (DateTimeOffset?)null,
            changedBy = (string?)null
        });

    private static string DatapadHref(FakeDatapad datapad) => $"{DatapadsHref}/{datapad.Id:D}";

    private static SirenAction Action(string name, string href, string method) =>
        new() { Name = name, Href = href, Method = method, Type = "application/json" };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}
