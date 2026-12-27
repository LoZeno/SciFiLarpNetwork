using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <summary>
/// Builds the Siren representations of the hacking plugs. Write actions are advertised only when
/// <paramref name="canWrite"/> is set; the server still authorizes every request.
/// </summary>
internal sealed class HackingPlugResources(IApplicationText text, string pathBase, bool canWrite)
{
    private const string JsonType = "application/json";

    private string PlugsPath => $"{pathBase}/api/v1/hacking-plugs";

    public SirenEntity<HackingPlugCollectionProperties> Plugs(IReadOnlyList<PlugSummary> plugs, bool includeArchived) =>
        new()
        {
            Class = ["hacking-plug-collection"],
            Properties = new HackingPlugCollectionProperties(
                text.GetLocalizedText("api.hackingPlugs"),
                text.GetLocalizedText("api.hackingPlugsDescription"),
                includeArchived),
            Entities =
            [
                .. plugs.Select(plug => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["hacking-plug"],
                    Href = PlugPath(plug.PlugId),
                    Properties = SirenJson.ToElement(plug),
                    Links = [UsesLink(plug.PlugId)],
                    Actions = Actions(plug)
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = includeArchived ? $"{PlugsPath}?includeArchived=true" : PlugsPath },
                new SirenLink { Rel = [SirenRelations.WithArchived], Href = $"{PlugsPath}?includeArchived=true" },
                new SirenLink { Rel = [SirenRelations.WithoutArchived], Href = PlugsPath },
                new SirenLink { Rel = [SirenRelations.LiveUpdates], Href = $"{pathBase}{HackingPlugHub.Path}" }
            ],
            Actions = CollectionActions()
        };

    public SirenEntity<PlugSummary> Plug(PlugSummary plug) =>
        new()
        {
            Class = ["hacking-plug"],
            Properties = plug,
            Links = PlugLinks(plug.PlugId),
            Actions = Actions(plug)
        };

    public SirenEntity<HackingPlugUsesProperties> Uses(Guid plugId, PlugUsePage page) =>
        new()
        {
            Class = ["hacking-plug-uses"],
            Properties = new HackingPlugUsesProperties(
                text.GetLocalizedText("hackingPlugs.uses"), page.PageNumber, page.PageCount, page.TotalCount),
            Entities =
            [
                .. page.Uses.Select(use => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["hacking-plug-use"],
                    Properties = SirenJson.ToElement(use)
                })
            ],
            Links = UsesPageLinks(plugId, page)
        };

    private string PlugPath(Guid plugId) => $"{PlugsPath}/{plugId:D}";

    private string UsesPath(Guid plugId, int pageNumber) => $"{PlugPath(plugId)}/uses?page={pageNumber}";

    private SirenLink UsesLink(Guid plugId) =>
        new()
        {
            Rel = [SirenRelations.HackingPlugUses],
            Href = $"{PlugPath(plugId)}/uses",
            Title = text.GetLocalizedText("hackingPlugs.uses")
        };

    private SirenLink[] PlugLinks(Guid plugId) =>
    [
        new() { Rel = ["self"], Href = PlugPath(plugId) },
        new() { Rel = ["collection"], Href = PlugsPath },
        UsesLink(plugId)
    ];

    private SirenLink[] UsesPageLinks(Guid plugId, PlugUsePage page)
    {
        var links = new List<SirenLink>
        {
            new() { Rel = ["self"], Href = UsesPath(plugId, page.PageNumber) },
            new() { Rel = [SirenRelations.HackingPlug], Href = PlugPath(plugId) },
            new() { Rel = [SirenRelations.First], Href = UsesPath(plugId, 1) },
            new() { Rel = [SirenRelations.Last], Href = UsesPath(plugId, page.PageCount) }
        };
        if (page.PageNumber > 1)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Previous], Href = UsesPath(plugId, page.PageNumber - 1) });
        }

        if (page.PageNumber < page.PageCount)
        {
            links.Add(new SirenLink { Rel = [SirenRelations.Next], Href = UsesPath(plugId, page.PageNumber + 1) });
        }

        return [.. links];
    }

    private SirenAction[] CollectionActions()
    {
        var preview = CardsAction("preview-hacking-plug-cards", $"{PlugsPath}/cards/preview", "api.previewHackingPlugCards");
        return canWrite
            ?
            [
                Action("create-hacking-plug", PlugsPath, "POST", "api.createHackingPlug",
                    [Field("plugId", "hidden", "hackingPlugs.plug", (Guid?)null), .. PlugFields(null)]),
                preview,
                CardsAction("print-hacking-plug-cards", $"{PlugsPath}/cards", "api.printHackingPlugCards")
            ]
            : [preview];
    }

    private SirenAction CardsAction(string name, string href, string titleKey) =>
        Action(name, href, "POST", titleKey, [Field("plugIds", "hidden", "api.hackingPlugs", (Guid[]?)null)]);

    private SirenAction[]? Actions(PlugSummary plug)
    {
        if (!canWrite)
        {
            return null;
        }

        var path = PlugPath(plug.PlugId);
        var version = Field("version", "hidden", "hackingPlugs.version", (long?)plug.Version);
        return
        [
            Action("update-hacking-plug", path, "PUT", "api.updateHackingPlug", [version, .. PlugFields(plug)]),
            plug.IsArchived
                ? Action("unarchive-hacking-plug", $"{path}/unarchive", "POST", "api.unarchiveHackingPlug", null)
                : Action("archive-hacking-plug", $"{path}/archive", "POST", "api.archiveHackingPlug", null)
        ];
    }

    private SirenField[] PlugFields(PlugSummary? plug) =>
    [
        Field("name", "text", "hackingPlugs.name", plug?.Name),
        Field("kind", "text", "hackingPlugs.kind", plug?.Kind),
        Field("level", "number", "hackingPlugs.level", plug?.Level),
        Field("boostLevels", "number", "hackingPlugs.boostLevels", plug?.BoostLevels),
        Field("ceilingDifficulty", "number", "hackingPlugs.ceilingDifficulty", plug?.CeilingDifficulty),
        Field("usageMode", "text", "hackingPlugs.usageMode", plug?.UsageMode),
        Field("remainingUses", "number", "hackingPlugs.remainingUses", plug?.RemainingUses)
    ];

    private SirenAction Action(string name, string href, string method, string titleKey, SirenField[]? fields) =>
        new()
        {
            Name = name,
            Href = href,
            Method = method,
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = fields
        };

    private SirenField Field<T>(string name, string type, string titleKey, T? value) =>
        new()
        {
            Name = name,
            Type = type,
            Title = text.GetLocalizedText(titleKey),
            Value = value is null ? null : SirenJson.ToElement(value)
        };
}
