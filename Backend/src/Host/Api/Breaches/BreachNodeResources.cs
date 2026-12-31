using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>Builds the Siren representations of the nodes of a breached network (WEBFORM-16).</summary>
/// <param name="showsLevels">Whether hackers see protection levels as numbers.</param>
internal sealed class BreachNodeResources(IApplicationText text, string pathBase, bool showsLevels)
{
    private string BreachPath => $"{new DeviceResources(text, pathBase).DevicePath}/breach";

    private string NodesPath => $"{BreachPath}/nodes";

    /// <param name="search">The search as it was asked, kept in the links to the other pages.</param>
    public SirenEntity<BreachNodePageProperties> Page(BreachNodePage page, string? search) =>
        new()
        {
            Class = ["breach-nodes", "collection"],
            Properties = new BreachNodePageProperties(page.PageNumber, page.PageCount, page.TotalCount),
            Entities =
            [
                .. page.Nodes.Select(node => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["breach-node"],
                    Href = NodePath(node),
                    Properties = SirenJson.ToElement(Properties(node)),
                    Actions = node is { IsOpen: false, Level: 0 } ? [OpenAction(node)] : null
                })
            ],
            Links =
            [
                PageLink("self", page.PageNumber, search),
                .. page.PageNumber > 1 ? [PageLink("prev", page.PageNumber - 1, search)] : Array.Empty<SirenLink>(),
                .. page.PageNumber < page.PageCount ? [PageLink("next", page.PageNumber + 1, search)] : Array.Empty<SirenLink>(),
                BreachLink()
            ]
        };

    public SirenEntity<BreachNodeProperties> OpenNode(BreachNode node) =>
        new()
        {
            Class = ["breach-node"],
            Properties = Properties(node),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = NodePath(node) },
                new SirenLink { Rel = [SirenRelations.BreachNodes], Href = NodesPath },
                .. node.Kind == BreachNodeKind.Storage
                    ? [new SirenLink { Rel = [SirenRelations.BreachFiles], Href = $"{NodePath(node)}/files" }]
                    : BreachMessageViews.Links(NodePath(node)),
                BreachLink()
            ]
        };

    private BreachNodeProperties Properties(BreachNode node) =>
        new(node.NodeId, node.Kind, node.Label, node.Level > 0, node.IsOpen, showsLevels ? node.Level : null,
            node.CooldownLeft is { } wait ? (int)Math.Ceiling(wait.TotalSeconds) : null);

    private SirenAction OpenAction(BreachNode node) =>
        new()
        {
            Name = "open-node",
            Href = $"{NodePath(node)}/open",
            Method = "POST",
            Type = "application/json",
            Title = text.GetLocalizedText("breach.openNode")
        };

    private string NodePath(BreachNode node) => $"{NodesPath}/{node.NodeId:D}";

    private SirenLink BreachLink() => new() { Rel = [SirenRelations.Breach], Href = BreachPath };

    private SirenLink PageLink(string relation, int pageNumber, string? search) =>
        new()
        {
            Rel = [relation],
            Href = string.IsNullOrWhiteSpace(search)
                ? $"{NodesPath}?page={pageNumber}"
                : $"{NodesPath}?page={pageNumber}&search={Uri.EscapeDataString(search.Trim())}"
        };
}
