using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.ViewModels.AdministratorAccounts;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.Conditions;
using SciFiLarpNetwork.Management.Tests.ViewModels.EventPrints;
using SciFiLarpNetwork.Management.Tests.ViewModels.GameSettings;
using SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;
using SciFiLarpNetwork.Management.Tests.ViewModels.Items;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.PersonalFiles;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.Tests.ViewModels.Substances;
using SciFiLarpNetwork.Management.Tests.ViewModels.WorkbenchProducts;
using SciFiLarpNetwork.Management.Tests.ViewModels.HackingLog;
using SciFiLarpNetwork.Management.Tests.ViewModels.HackingPlugs;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.Views;

namespace SciFiLarpNetwork.Management.Tests.Views;

/// <summary>
/// Opens every screen in every language, at each of <see cref="WindowSizes"/>, and checks that no control sticks out of
/// the control that holds it. Screens come from <see cref="NavigationScreen"/>, so a new screen fails
/// here until it has a fake API below.
/// </summary>
public sealed class ScreenLayoutTests
{
    private const double Tolerance = 0.5;

    /// <summary>The default window, a 1568x1087 pixel window at 175% scaling, and the smallest window allowed.</summary>
    private static readonly (double Width, double Height)[] WindowSizes = [(1080, 720), (896, 621), (720, 480)];

    private static readonly string[] Locales = ["en", "it"];

    private static readonly string[] PlugLists = ["PlugList", "UseList"];

    private static readonly string[] LogLists = ["EntryList", "DetailList"];

    public static TheoryData<NavigationScreen, string, double, double> Cases()
    {
        var cases = new TheoryData<NavigationScreen, string, double, double>();
        foreach (var screen in Enum.GetValues<NavigationScreen>().Where(screen => screen != NavigationScreen.ResourceSummary))
        {
            foreach (var locale in Locales)
            {
                foreach (var (width, height) in WindowSizes)
                {
                    cases.Add(screen, locale, width, height);
                }
            }
        }

        return cases;
    }

    public static TheoryData<string, double, double> RosterCases()
    {
        var cases = new TheoryData<string, double, double>();
        foreach (var locale in Locales)
        {
            foreach (var (width, height) in WindowSizes)
            {
                cases.Add(locale, width, height);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public Task NoControlSticksOutOfItsContainer(NavigationScreen screen, string locale, double width, double height) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(screen, locale, width, height);
        var view = ScreenView(window);

        var overflowing = view.GetVisualDescendants().OfType<Control>()
            .Where(control => control.IsEffectivelyVisible && !IsScrolledContent(view, control) && !IsInsideTextField(control)
                              && !IsDrawnElsewhereOrScaled(control))
            .Where(control => SticksOutOfItsParent(control) || IsCutOffText(control) || DrawsTextOutsideItself(control))
            .Select(Describe)
            .ToArray();

        window.Close();
        Assert.Empty(overflowing);
    });

    [Theory]
    [MemberData(nameof(RosterCases))]
    public Task RosterListsAreNotCoveredByTheirButtons(string locale, double width, double height) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.PlayerRoster, locale, width, height);
        var view = ScreenView(window);

        var covered = view.GetVisualDescendants().OfType<DockPanel>()
            .Where(panel => panel.IsEffectivelyVisible && !IsScrolledContent(view, panel))
            .SelectMany(CoveredParts)
            .ToArray();

        window.Close();
        Assert.Empty(covered);
    });

    [Fact]
    public Task SmallWindowScrollsTheScreen() => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.PlayerRoster, "it", 720, 480);
        var scroller = ScreenScroller(window);

        window.Close();
        Assert.True(Scrolls(scroller));
    });

    [Fact]
    public Task LongListScrollsByItselfWhenTheScreenFits() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        foreach (var number in Enumerable.Range(1, 40))
        {
            api.AddPlayer($"Player {number}");
        }

        var window = await ShowScreenAsync(api, NavigationScreen.PlayerRoster, "en", 1080, 720);
        var playerList = ScreenView(window).GetVisualDescendants().OfType<ListBox>().First();
        var listScroller = playerList.GetVisualDescendants().OfType<ScrollViewer>().First();

        window.Close();
        Assert.Equal(
            new { ScreenScrolls = false, ListScrolls = true },
            new { ScreenScrolls = Scrolls(ScreenScroller(window)), ListScrolls = Scrolls(listScroller) });
    });

    /// <summary>
    /// The check above skips scrolled content, so list rows are checked here: the long species and character type
    /// details must wrap inside their lists at the smallest window.
    /// </summary>
    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    public Task CharacterCategoryDetailsFitInsideTheirLists(string locale) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.CharacterCategories, locale, 720, 480);
        var cutOff = ScreenView(window).GetVisualDescendants().OfType<ListBox>()
            .SelectMany(list => list.GetVisualDescendants().OfType<TextBlock>())
            .Where(block => block.IsEffectivelyVisible && (IsCutOffText(block) || DrawsTextOutsideItself(block)))
            .Select(Describe)
            .ToArray();

        window.Close();
        Assert.Empty(cutOff);
    });

    /// <summary>
    /// The column headings sit outside their scrolling lists, and only the rows have buttons, so the headings must still
    /// start where the values below them start.
    /// </summary>
    [Theory]
    [InlineData("en", 1080, 720)]
    [InlineData("it", 1080, 720)]
    [InlineData("en", 720, 480)]
    public Task DeviceHeadingsStartWhereTheirColumnsStart(string locale, double width, double height) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.Devices, locale, width, height);
        var view = ScreenView(window);
        var misaligned = new[] { ("DeviceHeadings", "DeviceList"), ("CodeHeadings", "CodeList") }
            .SelectMany(pair => MisalignedHeadings(view, pair.Item1, pair.Item2))
            .ToArray();

        window.Close();
        Assert.Empty(misaligned);
    });

    [Theory]
    [InlineData("en", 1080, 720)]
    [InlineData("it", 1080, 720)]
    [InlineData("it", 720, 480)]
    public Task ProductHeadingsStartWhereTheirColumnsStart(string locale, double width, double height) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.WorkbenchProducts, locale, width, height);
        var view = ScreenView(window);
        var headings = view.FindControl<Grid>("ProductHeadings")!;
        var row = view.FindControl<ListBox>("ProductList")!.GetVisualDescendants().OfType<ListBoxItem>().First()
            .GetVisualDescendants().OfType<Grid>().First();
        var misaligned = headings.Children
            .Where(heading => Math.Abs(LeftEdge(heading, view) - LeftEdge(row.Children[headings.Children.IndexOf(heading)], view)) > 1)
            .Select(heading => $"{((TextBlock)heading).Text} at {LeftEdge(heading, view):F1}, its values at {LeftEdge(row.Children[headings.Children.IndexOf(heading)], view):F1}")
            .ToArray();

        window.Close();
        Assert.Empty(misaligned);
    });

    [Theory]
    [InlineData("en", 1080, 720)]
    [InlineData("it", 1080, 720)]
    [InlineData("it", 720, 480)]
    public Task PlugHeadingsStartWhereTheirColumnsStart(string locale, double width, double height) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.HackingPlugs, locale, width, height);
        var view = ScreenView(window);
        var misaligned = MisalignedHeadings(view, "UseHeadings", "UseList")
            .Concat(MisalignedHeadings(view, "PlugHeadings", "PlugList"))
            .ToArray();

        window.Close();
        Assert.Empty(misaligned);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    public Task PlugDetailsFitInsideTheirRows(string locale) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.HackingPlugs, locale, 720, 480);
        var cutOff = PlugLists
            .SelectMany(list => ScreenView(window).FindControl<ItemsControl>(list)!.GetVisualDescendants().OfType<TextBlock>())
            .Where(block => block.IsEffectivelyVisible && (IsCutOffText(block) || DrawsTextOutsideItself(block)))
            .Select(Describe)
            .ToArray();

        window.Close();
        Assert.Empty(cutOff);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    public Task LogEntriesAndDetailsFitInsideTheirLists(string locale) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.HackingLog, locale, 720, 480);
        var cutOff = LogLists
            .SelectMany(list => ScreenView(window).FindControl<ItemsControl>(list)!.GetVisualDescendants().OfType<TextBlock>())
            .Where(block => block.IsEffectivelyVisible && (IsCutOffText(block) || DrawsTextOutsideItself(block)))
            .Select(Describe)
            .ToArray();

        window.Close();
        Assert.Empty(cutOff);
    });

    /// <summary>The check above skips scrolled content, so the device rows are checked here at the smallest window.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    public Task DeviceDetailsFitInsideTheirRows(string locale) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.Devices, locale, 720, 480);
        var cutOff = ScreenView(window).FindControl<ItemsControl>("DeviceList")!.GetVisualDescendants().OfType<TextBlock>()
            .Where(block => block.IsEffectivelyVisible && (IsCutOffText(block) || DrawsTextOutsideItself(block)))
            .Select(Describe)
            .ToArray();

        window.Close();
        Assert.Empty(cutOff);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    public Task GameSettingsFitInsideTheirRows(string locale) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(NavigationScreen.GameSettings, locale, 720, 480);
        var cutOff = ScreenView(window).GetVisualDescendants().OfType<Control>()
            .Where(control => control.IsEffectivelyVisible && !IsInsideTextField(control)
                && (IsCutOffText(control) || DrawsTextOutsideItself(control)))
            .Select(Describe)
            .ToArray();

        window.Close();
        Assert.Empty(cutOff);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task GameSettingsAreEditableOnlyByAdministrators(bool canWrite) => AvaloniaUi.Run(async () =>
    {
        var window = await ShowScreenAsync(new FakeGameSettingsApi { CanWrite = canWrite }, NavigationScreen.GameSettings, "en", 1080, 720);
        var inputs = ScreenView(window).GetVisualDescendants().OfType<Control>()
            .Where(control => control is TextBox or CheckBox)
            .Select(control => control is TextBox box ? !box.IsReadOnly : control.IsEnabled)
            .ToArray();

        window.Close();
        Assert.Equal(Enumerable.Repeat(canWrite, 33), inputs);
    });

    private static IEnumerable<string> MisalignedHeadings(Control view, string headingsName, string listName)
    {
        var headings = view.FindControl<Grid>(headingsName)!;
        var firstRow = view.FindControl<ItemsControl>(listName)!.GetVisualDescendants().OfType<Grid>()
            .First(grid => grid.ColumnDefinitions.Count == headings.ColumnDefinitions.Count);
        return headings.Children.OfType<TextBlock>()
            .Select(heading => (Heading: heading, Cell: firstRow.Children.First(cell => Grid.GetColumn(cell) == Grid.GetColumn(heading))))
            .Where(pair => Math.Abs(LeftEdge(pair.Heading, view) - LeftEdge(pair.Cell, view)) > 1)
            .Select(pair => $"{pair.Heading.Text} at {LeftEdge(pair.Heading, view):F0}, its values at {LeftEdge(pair.Cell, view):F0}");
    }

    private static double LeftEdge(Control control, Visual root) => control.TranslatePoint(default, root)!.Value.X;

    private static ScrollViewer ScreenScroller(MainWindow window) => ScreenView(window).FindAncestorOfType<ScrollViewer>()!;

    private static bool Scrolls(ScrollViewer scroller) => scroller.Extent.Height > scroller.Viewport.Height + Tolerance;

    private static Task<MainWindow> ShowScreenAsync(NavigationScreen screen, string locale, double width, double height) =>
        ShowScreenAsync(CreateApi(screen), screen, locale, width, height);

    private static async Task<MainWindow> ShowScreenAsync(
        IManagementApiClient api, NavigationScreen screen, string locale, double width, double height)
    {
        var viewModel = new MainWindowViewModel(api, new NullSettingsStore(), new JsonLocalizer(),
            new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(), new FakeCardTemplateDialogs(),
            new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(),
            new ManagementSettings(Locale: locale));
        var window = new MainWindow(viewModel) { Width = width, Height = height };
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems.Single(item => item.Screen == screen);
        Settle(window);
        if (viewModel.PersonalFiles is { } personalFiles)
        {
            // The screen stays nearly empty until a character is found.
            personalFiles.SearchText = "Kira";
            await personalFiles.FindCharactersCommand.ExecuteAsync();
            Settle(window);
            personalFiles.SelectedStorage = personalFiles.Storages[0];
            for (var attempt = 0; personalFiles.TreeRoots.Count == 0 && attempt < 100; attempt++)
            {
                await Task.Delay(10);
                Settle(window);
            }

            personalFiles.SelectedNode = personalFiles.TreeRoots[0].Children[0];
            Settle(window);
        }

        SelectFirstEntryOfEveryList(ScreenView(window));
        Settle(window);
        return window;
    }

    private static IManagementApiClient CreateApi(NavigationScreen screen) => screen switch
    {
        NavigationScreen.TalentCatalog => TalentCatalogApi(),
        NavigationScreen.CharacterCategories => CharacterCategoriesApi(),
        NavigationScreen.NetworkCatalog => NetworkCatalogApi(),
        NavigationScreen.PlayerRoster => PlayerRosterApi(),
        NavigationScreen.CharacterStats => CharacterStatsApi(),
        NavigationScreen.CardTemplates => new FakeCardTemplateApi(),
        NavigationScreen.Events => EventsApi(),
        NavigationScreen.Messages => MessagesApi(),
        NavigationScreen.PersonalFiles => PersonalFilesApi(),
        NavigationScreen.News => NewsApi(),
        NavigationScreen.Items => ItemsApi(),
        NavigationScreen.Substances => SubstancesApi(),
        NavigationScreen.Datapads => DatapadsApi(),
        NavigationScreen.Conditions => ConditionsApi(),
        NavigationScreen.EventPrints => EventPrintsApi(),
        NavigationScreen.AdministratorAccounts => AdministratorAccountsApi(),
        NavigationScreen.Devices => DevicesApi(),
        NavigationScreen.GameSettings => new FakeGameSettingsApi(),
        NavigationScreen.WorkbenchProducts => WorkbenchProductsApi(),
        NavigationScreen.HackingPlugs => HackingPlugsApi(),
        NavigationScreen.HackingLog => HackingLogApi(),
        _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, "Add a fake API for this screen.")
    };

    private static FakeWorkbenchProductApi WorkbenchProductsApi()
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Calm drops");
        api.Add($"Sleeping gas of the long night {new string('g', 30)}", "WWWWWW");
        return api;
    }

    private static FakeHackingPlugApi HackingPlugsApi()
    {
        var api = new FakeHackingPlugApi();
        api.Add($"Skeleton key of the long night {new string('g', 30)}").Uses.AddRange(
            Enumerable.Repeat(($"Commander Kira of the blue fleet {new string('k', 20)}", "datapadFolder"), 30));
        var booster = api.Add("Zapper");
        booster.Kind = "boost";
        booster.BoostLevels = 12.75m;
        booster.CeilingDifficulty = 20;
        booster.UsageMode = "permanent";
        booster.RemainingUses = null;
        foreach (var number in Enumerable.Range(1, 30))
        {
            api.Add($"Spare key {number}");
        }

        return api;
    }

    private static FakeHackingLogApi HackingLogApi()
    {
        var api = new FakeHackingLogApi { MilitaryName = $"Military net of the outer rim {new string('m', 30)}" };
        foreach (var number in Enumerable.Range(1, 50))
        {
            api.Add(new FakeHackingLogEntry($"Captain's log {number} {new string('c', 50)}")
            {
                Kind = "challengeTargetChanged",
                Target = "datapadFolder",
                NetworkId = FakeHackingLogApi.MilitaryId,
                DeviceId = Guid.NewGuid(),
                DeviceName = $"Bridge tablet {new string('b', 40)}",
                BreachId = Guid.NewGuid(),
                Failure = "sessionEnded",
                PlugName = $"Skeleton key {new string('k', 40)}"
            });
        }

        return api;
    }

    private static FakeCatalogApi TalentCatalogApi()
    {
        var api = new FakeCatalogApi();
        api.AddSkill("First aid", api.AddTalent("Medicine"));
        return api;
    }

    private static FakeCatalogApi CharacterCategoriesApi()
    {
        var api = new FakeCatalogApi();
        var empath = api.AddTalent("Empathic resonance");
        var species = api.AddSpecies("Ancient Andromedan voyagers");
        species.BaselineSkills =
        [
            (api.AddSkill("Interstellar cartography", empath).Id, 1),
            (api.AddSkill("Zero-gravity acrobatics", empath).Id, 3),
            (api.AddSkill("Telepathic communication", empath).Id, 1)
        ];
        var characterType = api.AddCharacterType("Freelance starship engineer");
        characterType.TalentLimit = 12;
        characterType.BaselineTalentId = empath.Id;
        return api;
    }

    private static FakeNetworkApi NetworkCatalogApi()
    {
        var api = new FakeNetworkApi();
        api.AddNetwork("CIV", "Civilian net", isDefault: true);
        return api;
    }

    private static FakePlayerApi PlayerRosterApi()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira").SignInUserName = "commander-kira-of-the-blue-fleet";
        return api;
    }

    private static FakePlayerApi CharacterStatsApi()
    {
        var api = new FakePlayerApi();
        api.AddStat("Rank", "number");
        api.AddStat("Combat training with long and short blades", "text", isArchived: true);
        return api;
    }

    private static IManagementApiClient PersonalFilesApi()
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Corporate network with a rather long name", storageId: Guid.NewGuid());
        api.AddStorage("Crew", isOpen: false);
        var folder = storage.AddFolder("Mission logs from the long expedition", encryptionLevel: 2);
        foreach (var number in Enumerable.Range(1, 30))
        {
            storage.AddFile($"Log entry with a rather long title {number}", folder,
                string.Join("\n", Enumerable.Range(0, 200).Select(line => $"Line {line} of a long file.")));
        }

        return api.Client;
    }

    private static FakeLarpEventApi EventsApi()
    {
        var api = new FakeLarpEventApi();
        var fort = api.AddEvent("Fort", true, new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 10));
        fort.Registrations[FakeLarpEventApi.KiraId] = [.. fort.Days.Select(day => day.Id)];
        fort.ExperienceHistory[FakeLarpEventApi.KiraId] = [.. Enumerable.Repeat(1, 30)];
        return api;
    }

    /// <summary>A reply with a long title, every character as recipient, and a long text, so every detail is shown.</summary>
    /// <summary>Stories active whenever the test runs, one long, with headings, lists, a picture, and a video.</summary>
    private static FakeNewsApi NewsApi()
    {
        var api = new FakeNewsApi();
        var picture = api.AddMedia("Harbour at dawn", isVideo: false);
        var video = api.AddMedia("Launch of the fleet", isVideo: true);
        var body = string.Join("\n\n",
        [
            "# Fleet arrives",
            $"![Harbour at dawn](media:{picture.Id:D})",
            $"![Launch of the fleet](media:{video.Id:D}?autoplay&loop&controls)",
            "- **First** point with a rather long line of text that has to wrap inside the preview",
            .. Enumerable.Range(0, 60).Select(line => $"Line {line} of a long *story* text.")
        ]);
        var start = DateTimeOffset.UtcNow.AddDays(-30);
        api.AddStory($"Fleet {new string('t', 120)}", FakeNewsApi.CoreId, start, start.AddYears(5), body);
        api.Stories[0] = api.Stories[0] with
        {
            Byline = "Port Authority of the outer ring",
            Planting = new FakePlanting(FakeNewsApi.OdoId, start, 7, 5),
            Flag = new FakeFlag(FakeNewsApi.KiraId, start)
        };
        foreach (var number in Enumerable.Range(1, 30))
        {
            api.AddStory($"Story {number}", FakeNewsApi.CoreId, start.AddMinutes(number), start.AddYears(5));
        }

        return api;
    }

    private static FakeItemApi ItemsApi()
    {
        var api = new FakeItemApi();
        var cell = api.AddItem("Power cell");
        var blaster = api.AddItem($"Blaster {new string('b', 50)}");
        blaster.Description = string.Join(" ", Enumerable.Range(0, 80).Select(word => $"word{word}"));
        blaster.Effect = "Deals two wounds at range.";
        blaster.Cost = 999_999;
        blaster.Charges = 12;
        blaster.ExpiresOn = new DateOnly(2027, 5, 1);
        blaster.Components.Add((cell.Id, 2));
        foreach (var _ in Enumerable.Range(0, 12))
        {
            api.AddCopy(blaster);
        }

        return api;
    }

    /// <summary>A datapad with a long name and description, a deep tree with long names, a long file, and copies.</summary>
    private static FakeDatapadApi DatapadsApi()
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad($"Captain's log {new string('c', 50)}", hackingDifficulty: 3);
        datapad.Description = string.Join(" ", Enumerable.Range(0, 80).Select(word => $"word{word}"));
        FakeDatapadFolder? parent = null;
        foreach (var depth in Enumerable.Range(1, 8))
        {
            parent = api.AddFolder(datapad, $"Folder {depth} {new string('f', 40)}", parent, encryptionLevel: depth);
        }

        api.AddFile(datapad, $"Orders {new string('o', 60)}", parent, string.Join("\n\n",
            ["# Orders", .. Enumerable.Range(0, 40).Select(line => $"Line {line} of a long *file* text.")]), encryptionLevel: 12);
        api.AddDeletedFile(datapad, $"Deleted {new string('d', 60)}");
        foreach (var _ in Enumerable.Range(0, 12))
        {
            api.AddCopy(datapad);
        }

        return api;
    }

    /// <summary>Long device names, many networks on each device, and many unused codes.</summary>
    private static SciFiLarpNetwork.Management.Tests.ViewModels.Devices.FakeDeviceApi DevicesApi()
    {
        var api = SciFiLarpNetwork.Management.Tests.ViewModels.Devices.FakeDeviceApi.WithNetworks();
        foreach (var number in Enumerable.Range(1, 6))
        {
            api.Networks.Add(new SciFiLarpNetwork.Management.Tests.ViewModels.Devices.FakeNetwork(Guid.NewGuid(), $"Group network {number}", "green"));
        }

        api.Networks[2].IsEnabled = false;
        foreach (var number in Enumerable.Range(1, 12))
        {
            api.AddDevice($"Terminal {number} {new string('b', 50)}", [.. api.Networks]);
            api.AddCode([.. api.Networks]);
        }

        return api;
    }

    /// <summary>
    /// The only administrator selected, so the last-administrator note shows, with a long user name and many accounts.
    /// </summary>
    private static FakeAdministratorAccountApi AdministratorAccountsApi()
    {
        var api = new FakeAdministratorAccountApi();
        api.AddAccount($"admin {new string('a', 58)}", SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts.AdministratorRoles.Administrator);
        foreach (var number in Enumerable.Range(1, 30))
        {
            api.AddAccount($"reader {number}", SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts.AdministratorRoles.Reader);
        }

        return api;
    }

    /// <summary>A character with a long name and many conditions, one with a long name and a long description.</summary>
    private static FakeConditionApi ConditionsApi()
    {
        var api = new FakeConditionApi();
        var kira = api.AddCharacter($"Kira {new string('k', 60)}");
        api.AddCharacter("Odo", isArchived: true);
        var fever = api.AddCondition($"Fever {new string('f', 58)}",
            string.Join(" ", Enumerable.Range(0, 300).Select(word => $"word{word}")));
        FakeConditionApi.Assign(kira, fever);
        foreach (var number in Enumerable.Range(1, 30))
        {
            FakeConditionApi.Assign(kira, api.AddCondition($"Condition {number}"));
        }

        return api;
    }

    /// <summary>An event with a long name and a long item group, one entry with a long name and type, one archived.</summary>
    private static FakeEventPrintApi EventPrintsApi()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent($"Fort weekend {new string('f', 60)}");
        api.AddEvent("Moon base", status: "closed");
        var type = api.AddType("item", $"Tool {new string('t', 50)}");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", $"Scanner {new string('s', 60)}", type, isArchived: true), 50);
        foreach (var number in Enumerable.Range(1, 30))
        {
            FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", $"Item {number}", type), number);
        }

        return api;
    }

    private static FakeSubstanceApi SubstancesApi()
    {
        var api = new FakeSubstanceApi();
        var salt = api.AddIngredient("Salt");
        var antidote = api.AddSubstance($"Antidote {new string('a', 50)}", api.AddType($"Serum {new string('s', 50)}", "medicine"));
        antidote.Description = string.Join(" ", Enumerable.Range(0, 80).Select(word => $"word{word}"));
        antidote.Effect = "Cures one poison.";
        antidote.Cost = 999_999;
        antidote.Efficacy = 999;
        antidote.UseMode = "inhalation";
        antidote.ExpiresOn = new DateOnly(2027, 5, 1);
        antidote.Ingredients.Add((salt.Id, 2));
        foreach (var _ in Enumerable.Range(0, 12))
        {
            api.AddCopy(antidote);
        }

        return api;
    }

    private static FakeMessageApi MessagesApi()
    {
        var api = new FakeMessageApi();
        foreach (var number in Enumerable.Range(4, 40))
        {
            api.Characters[Guid.NewGuid()] = (number, $"Character with a rather long name {number}");
        }

        var source = api.AddMessage("Supply run", FakeMessageApi.KiraId, FakeMessageApi.OdoId);
        api.Messages.Add(new FakeMessage(Guid.NewGuid(), FakeMessageApi.OdoId, [.. api.Characters.Keys, Guid.NewGuid()],
            $"Re: {new string('t', 120)}", string.Join("\n", Enumerable.Range(0, 200).Select(line => $"Line {line} of a long message text.")),
            source.SentAtUtc.AddHours(1), source.Id));
        return api;
    }

    private static void SelectFirstEntryOfEveryList(Control view)
    {
        foreach (var list in view.GetVisualDescendants().OfType<ListBox>().Where(list => list.ItemCount > 0))
        {
            list.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void Settle(Window window)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    /// <summary>The open screen, not the views inside it.</summary>
    private static UserControl ScreenView(MainWindow window) =>
        window.GetVisualDescendants().OfType<UserControl>()
            .Single(view => view.IsEffectivelyVisible && view.FindAncestorOfType<UserControl>() is null);

    /// <summary>Rows of a list may lie outside the list: the list scrolls them into view.</summary>
    private static bool IsScrolledContent(Control view, Control control) =>
        control.GetVisualAncestors().TakeWhile(ancestor => !ReferenceEquals(ancestor, view)).OfType<ScrollContentPresenter>().Any();

    /// <summary>
    /// A text field scrolls its own text, so its placeholder and text may be wider than the field. A number field lays its
    /// text box over its own border by design.
    /// </summary>
    private static bool IsInsideTextField(Control control) =>
        control.GetVisualAncestors().Any(ancestor => ancestor is TextBox or NumericUpDown);

    /// <summary>
    /// A drop-down list's popup anchor draws nothing in place (its list opens in an overlay), and a viewbox's content is
    /// larger than the viewbox by design because the viewbox scales it down to fit, as for a drop-down arrow.
    /// </summary>
    private static bool IsDrawnElsewhereOrScaled(Control control) =>
        control is Avalonia.Controls.Primitives.Popup || control.GetVisualParent() is Viewbox;

    private static IEnumerable<string> CoveredParts(DockPanel panel)
    {
        var parts = panel.Children.Where(child => child.IsVisible && child.Bounds.Width > 0 && child.Bounds.Height > 0).ToArray();
        return parts.SelectMany((part, index) => parts.Skip(index + 1)
            .Where(other => part.Bounds.Intersect(other.Bounds) is { Width: > Tolerance, Height: > Tolerance })
            .Select(other => $"{Describe(part)} covers {Describe(other)}"));
    }

    private static bool SticksOutOfItsParent(Control control)
    {
        if (control.GetVisualParent() is not Control parent)
        {
            return false;
        }

        var bounds = new Rect(control.TranslatePoint(default, parent)!.Value, control.Bounds.Size);
        return bounds.X < -Tolerance
            || bounds.Y < -Tolerance
            || bounds.Right > parent.Bounds.Width + Tolerance
            || bounds.Bottom > parent.Bounds.Height + Tolerance;
    }

    /// <summary>Text on one line that is wider than its block, so the end of it is cut off without an ellipsis.</summary>
    private static bool IsCutOffText(Control control) =>
        control is TextBlock { TextWrapping: Avalonia.Media.TextWrapping.NoWrap, TextTrimming: var trimming } block
        && trimming == Avalonia.Media.TextTrimming.None
        && block.TextLayout.WidthIncludingTrailingWhitespace > block.Bounds.Width - block.Padding.Left - block.Padding.Right + Tolerance;

    /// <summary>
    /// A line of text placed partly outside its block, so the block's clip hides it: for example text centred in a
    /// wider width than the block was finally given.
    /// </summary>
    private static bool DrawsTextOutsideItself(Control control) =>
        control is TextBlock block
        && block.TextLayout.TextLines.Any(line =>
            line.Start < -Tolerance
            || line.Start + line.Width > block.Bounds.Width - block.Padding.Left - block.Padding.Right + Tolerance);

    private static string Describe(Control control)
    {
        var parent = (Control)control.GetVisualParent()!;
        var bounds = new Rect(control.TranslatePoint(default, parent)!.Value, control.Bounds.Size);
        return $"{control.GetType().Name} '{Text(control)}' at {bounds} in {parent.GetType().Name} {parent.Bounds.Size}";
    }

    private static string? Text(Control control) => control switch
    {
        TextBlock block => block.Text,
        ContentControl content => content.Content?.ToString(),
        _ => control.Name
    };
}
