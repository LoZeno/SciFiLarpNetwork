using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.DatapadReaders;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>Builds the Siren representations of the Computer screen (WEBFORM-22).</summary>
internal sealed class ComputerResources(IApplicationText text, string pathBase)
{
    private const string Route = "/api/v1/device/computer";
    private const string JsonType = "application/json";

    public static CharacterFeature Feature { get; } =
        new(SirenRelations.Computer, Route, "computer.title", [GameFlag.AccessCybersecurity, GameFlag.AccessHacking]);

    private string ScreenPath => $"{pathBase}{Route}";

    private string RemoteNetworksPath => $"{pathBase}{RemoteHackingController.NetworksRoute}";

    /// <returns>The screen with an action for each section the character's flags open.</returns>
    public SirenEntity<ComputerScreenProperties> Screen(IReadOnlySet<GameFlag> gameFlags) =>
        new()
        {
            Class = ["computer-screen"],
            Properties = new ComputerScreenProperties(EncryptionRules.RequestCodeLength, CopyQrCodes.Length),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ScreenPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" },
                .. gameFlags.Contains(GameFlag.GivesRemoteHacking)
                    ?
                    [
                        new SirenLink { Rel = [SirenRelations.RemoteNetworks], Href = RemoteNetworksPath },
                        new SirenLink { Rel = [SirenRelations.HackingSession], Href = $"{pathBase}/api/v1/device/hacking-session" }
                    ]
                    : Array.Empty<SirenLink>()
            ],
            Actions =
            [
                .. new (GameFlag Flag, SirenAction Action)[]
                {
                    (GameFlag.AccessCybersecurity, OpenAction("computer.openRequest",
                        new SirenField { Name = "code", Type = "text", Title = text.GetLocalizedText("encryption.requestCode") })),
                    (GameFlag.AccessCybersecurity,
                        OpenDatapadAction("open-datapad-to-encrypt", "datapads-to-encrypt", "computer.encryptDatapad")),
                    (GameFlag.AccessHacking,
                        OpenDatapadAction("open-datapad", "datapad-openings", "computer.hackDatapad"))
                }.Where(section => gameFlags.Contains(section.Flag)).Select(section => section.Action)
            ]
        };

    /// <param name="open">The network the hacker is in, if any.</param>
    /// <returns>The networks that can be hacked from here, by name, with what a challenge is started on.</returns>
    public SirenEntity<RemoteNetworksProperties> RemoteNetworks(IEnumerable<NetworkSummary> reachable, NetworkSummary? open,
        bool showsLevels) =>
        new()
        {
            Class = ["remote-networks"],
            Properties = new RemoteNetworksProperties(open?.NetworkId, open?.Name),
            Entities =
            [
                .. reachable.OrderBy(network => network.Name, StringComparer.CurrentCulture).Select(network => new SirenSubEntity
                {
                    Rel = [SirenRelations.Network],
                    Class = ["remote-network"],
                    Properties = SirenJson.ToElement(new RemoteNetworkProperties(
                        network.NetworkId, network.Name, showsLevels ? network.ProtectionLevel : null))
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = RemoteNetworksPath },
                new SirenLink { Rel = [SirenRelations.Computer], Href = ScreenPath }
            ]
        };

    public string DatapadPath(Guid openingId) => $"{ScreenPath}/datapad-openings/{openingId:D}";

    /// <summary>
    /// The datapad with what a challenge is started on: the identifiers, names and locks. The text of a file is only on the
    /// Datapads screen, which the <see cref="SirenRelations.OpenedDatapad"/> link opens.
    /// </summary>
    public SirenEntity<HackedDatapadProperties> Datapad(OpenedDatapad datapad) =>
        new()
        {
            Class = ["hacked-datapad"],
            Properties = new HackedDatapadProperties(
                datapad.OpeningId, datapad.DatapadId, datapad.Name, datapad.IsProtected, datapad.IsReadWrite,
                datapad.Level),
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
                    Properties = SirenJson.ToElement(file)
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = DatapadPath(datapad.OpeningId) },
                new SirenLink { Rel = [SirenRelations.Computer], Href = ScreenPath },
                new SirenLink
                {
                    Rel = [SirenRelations.OpenedDatapad],
                    Href = new DatapadReaderResources(text, pathBase).OpeningPath(datapad.OpeningId)
                }
            ]
        };

    public string DatapadToEncryptPath(Guid openingId) => $"{ScreenPath}/datapads-to-encrypt/{openingId:D}";

    /// <summary>
    /// The datapad's names and locks. On a read-write datapad, the datapad itself and each open folder and file link the
    /// levels it can get.
    /// </summary>
    public SirenEntity<HackedDatapadProperties> DatapadToEncrypt(OpenedDatapad datapad)
    {
        return new SirenEntity<HackedDatapadProperties>
        {
            Class = ["datapad-to-encrypt"],
            Properties = new HackedDatapadProperties(
                datapad.OpeningId, datapad.DatapadId, datapad.Name, datapad.IsProtected, datapad.IsReadWrite, Level: null),
            Entities =
            [
                .. datapad.Folders.Select(folder => new SirenSubEntity
                {
                    Rel = [SirenRelations.DatapadFolder],
                    Class = ["datapad-folder"],
                    Properties = SirenJson.ToElement(folder),
                    Links = LevelsLinks(folder.FolderId, folder.IsLocked)
                }),
                .. datapad.Files.Select(file => new SirenSubEntity
                {
                    Rel = [SirenRelations.DatapadFile],
                    Class = ["datapad-file"],
                    Properties = SirenJson.ToElement(file),
                    Links = LevelsLinks(file.FileId, file.IsLocked)
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = DatapadToEncryptPath(datapad.OpeningId) },
                new SirenLink { Rel = [SirenRelations.Computer], Href = ScreenPath },
                .. LevelsLinks(datapad.DatapadId, datapad.IsProtected)
            ]
        };

        SirenLink[] LevelsLinks(Guid itemId, bool isLocked) =>
            datapad.IsReadWrite && !isLocked
                ?
                [
                    new SirenLink
                    {
                        Rel = [SirenRelations.EncryptionLevels],
                        Href = $"{DatapadToEncryptPath(datapad.OpeningId)}/items/{itemId:D}/levels"
                    }
                ]
                : [];
    }

    /// <returns>The levels, with the action to encrypt while one is left.</returns>
    public SirenEntity<DatapadEncryptionLevelsProperties> EncryptionLevels(DatapadEncryptionLevels levels) =>
        new()
        {
            Class = ["datapad-encryption-levels"],
            Properties = new DatapadEncryptionLevelsProperties(
                levels.ItemKind, levels.ItemId, levels.Name, levels.GameId, levels.Choices, levels.MaxKeystrokesPerSecond),
            Links = [new SirenLink { Rel = [SirenRelations.Computer], Href = ScreenPath }],
            Actions = levels.Choices.Count > 0 ? [StartEncryptionAction(levels), EncryptAction(levels)] : []
        };

    public SirenEntity<EncryptedDatapadItemProperties> Encrypted(Guid openingId, EncryptedDatapadItem encrypted) =>
        new()
        {
            Class = ["encrypted-datapad-item"],
            Properties = new EncryptedDatapadItemProperties(encrypted.ItemId, encrypted.Level),
            Links = [new SirenLink { Rel = ["up"], Href = DatapadToEncryptPath(openingId) }]
        };

    public SirenEntity<OpenedEncryptionRequestProperties> Opened(OpenedEncryptionRequest request) =>
        new()
        {
            Class = ["opened-encryption-request"],
            Properties = new OpenedEncryptionRequestProperties(
                request.EncryptionRequestId, request.GameId, request.ItemKind, request.OwnerInboxName, request.IsMove,
                request.Choices, request.MaxKeystrokesPerSecond),
            Links = [new SirenLink { Rel = [SirenRelations.Computer], Href = ScreenPath }],
            Actions = [ApproveAction(request.EncryptionRequestId)]
        };

    public SirenEntity<EncryptionApprovalProperties> Approved(EncryptionApproval approval) =>
        new()
        {
            Class = ["encryption-approval"],
            Properties = new EncryptionApprovalProperties(approval.EncryptionRequestId, approval.Level),
            Links = [new SirenLink { Rel = [SirenRelations.Computer], Href = ScreenPath }]
        };

    /// <summary>The owner's <b>Approve it myself</b>: it opens their own request, as a helper does with its code.</summary>
    public SirenAction OpenOwnAction(string code) =>
        OpenAction("encryption.approveMyself",
            new SirenField { Name = "code", Type = "hidden", Value = SirenJson.ToElement(code) });

    private SirenAction OpenAction(string titleKey, SirenField code) =>
        new()
        {
            Name = "open-encryption-request",
            Href = $"{ScreenPath}/encryption-requests",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = [code]
        };

    private SirenAction StartEncryptionAction(DatapadEncryptionLevels levels) =>
        new()
        {
            Name = "start-datapad-encryption",
            Href = $"{DatapadToEncryptPath(levels.OpeningId)}/items/{levels.ItemId:D}/encryption-start",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("encryption.encrypt"),
            Fields =
            [
                new SirenField { Name = "version", Type = "hidden", Value = SirenJson.ToElement(levels.Version) },
                new SirenField { Name = "playedSeconds", Type = "hidden" }
            ]
        };

    private SirenAction EncryptAction(DatapadEncryptionLevels levels) =>
        new()
        {
            Name = "encrypt-datapad-item",
            Href = $"{DatapadToEncryptPath(levels.OpeningId)}/items/{levels.ItemId:D}/encryption",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("encryption.encrypt"),
            Fields =
            [
                new SirenField { Name = "requestId", Type = "hidden" },
                new SirenField { Name = "level", Type = "number", Title = text.GetLocalizedText("computer.newLevel") },
                new SirenField { Name = "version", Type = "hidden", Value = SirenJson.ToElement(levels.Version) }
            ]
        };

    private SirenAction OpenDatapadAction(string name, string route, string titleKey) =>
        new()
        {
            Name = name,
            Href = $"{ScreenPath}/{route}",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields =
            [
                new SirenField { Name = "accessCode", Type = "text", Title = text.GetLocalizedText("datapads.accessCode") }
            ]
        };

    private SirenAction ApproveAction(Guid encryptionRequestId) =>
        new()
        {
            Name = "approve-encryption-request",
            Href = $"{ScreenPath}/encryption-requests/{encryptionRequestId:D}/approval",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("computer.approve"),
            Fields =
            [
                new SirenField { Name = "requestId", Type = "hidden" },
                new SirenField { Name = "level", Type = "number", Title = text.GetLocalizedText("computer.levelGiven") }
            ]
        };
}
