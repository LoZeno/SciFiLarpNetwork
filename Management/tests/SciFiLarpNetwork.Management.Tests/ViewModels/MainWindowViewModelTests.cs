using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using System.Net;
using System.Text.Json;
using NSubstitute;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.ViewModels;

namespace SciFiLarpNetwork.Management.Tests.ViewModels;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public async Task ConnectAsyncLoadsNavigationAndDisplaysAdvertisedActions()
    {
        var apiClient = ApiDiscovering(Task.FromResult(new ApiDiscovery(
            Resource(
                """{"title":"Administration","description":"Choose a management area."}""",
                [new SirenAction
                {
                    Name = "inspect",
                    Href = "/api/v1",
                    Method = "GET",
                    Title = "Inspect"
                }]),
            [
                new SirenLink
                {
                    Rel = [SirenRelations.Navigation],
                    Href = "/api/v1/messages",
                    Title = "Messages"
                }
            ])));
        var settingsStore = CreateSettingsStore();
        var saveAttempts = RecordSaveAttempts(settingsStore);
        var viewModel = CreateViewModel(apiClient, settingsStore);

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                Status = "API connection established",
                Title = "Administration",
                Summary = "Choose a management area.",
                Actions = "Inspect",
                Navigation = (NavigationItem?)new NavigationItem("Messages", "/api/v1/messages"),
                Settings = (ManagementSettings?)new ManagementSettings(viewModel.ApiBaseUrl, "en")
            },
            new
            {
                Status = viewModel.StatusMessage,
                Title = viewModel.ResourceTitle,
                Summary = viewModel.ResourceSummary,
                Actions = string.Join(',', viewModel.AvailableActions),
                Navigation = viewModel.NavigationItems.SingleOrDefault(),
                Settings = saveAttempts.LastOrDefault()
            });
    }

    [Fact]
    public async Task SelectingANavigationItemOpensItsSirenLink()
    {
        var apiClient = CreateApi();
        ReturnResource(apiClient, Resource("""{"title":"News","description":"Current bulletins"}"""));
        var openedHrefs = RecordOpenedHrefs(apiClient);
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());
        viewModel.NavigationItems.Add(new NavigationItem("News", "/api/v1/news"));

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal(
            new { Href = "/api/v1/news", Title = "News", Summary = "Current bulletins" },
            new
            {
                Href = openedHrefs.LastOrDefault() ?? string.Empty,
                Title = viewModel.ResourceTitle,
                Summary = viewModel.ResourceSummary
            });
    }

    [Fact]
    public async Task ConnectAsyncLocalizesMachineReadableAuthorizationErrors()
    {
        var apiClient = ApiFailingDiscovery(new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden));
        var viewModel = CreateViewModel(
            apiClient,
            CreateSettingsStore(),
            new ManagementSettings(Locale: "it"));

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("Non hai l'autorizzazione per eseguire questa operazione.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ConnectAsyncMapsHttpFallbackErrorsToLocalizedStatus()
    {
        var apiClient = ApiFailingDiscovery(new ManagementApiException("http.404", HttpStatusCode.NotFound));
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("The requested information could not be found.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ConnectAsyncShowsConnectionErrorWhenBackendIsUnavailable()
    {
        var apiClient = ApiFailingDiscovery(new HttpRequestException());
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("The network service is unavailable", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ConnectAsyncReportsInvalidApiUrl()
    {
        var urlClient = ApiFailingDiscovery(new UriFormatException());
        var urlViewModel = CreateViewModel(urlClient, CreateSettingsStore());
        await urlViewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("Enter a valid value.", urlViewModel.StatusMessage);
    }

    [Fact]
    public async Task ConnectAsyncReportsSettingsWriteFailure()
    {
        var settingsStore = SettingsStoreFailingWith(new IOException());
        var settingsViewModel = CreateViewModel(CreateApi(), settingsStore);
        await settingsViewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("Management settings could not be saved.", settingsViewModel.StatusMessage);
    }

    [Fact]
    public void LocaleChangePersistsPreferenceAndUpdatesLocalizedLabels()
    {
        var settingsStore = CreateSettingsStore();
        var saveAttempts = RecordSaveAttempts(settingsStore);
        var viewModel = CreateViewModel(CreateApi(), settingsStore);

        viewModel.ApiBaseUrl = "http://localhost:5001/api";
        viewModel.Locale = "it";

        Assert.Equal(
            new
            {
                LocaleIndex = 1,
                ConnectLabel = "Connetti",
                WindowTitle = "Sci-Fi LARP Network",
                ConnectionHeading = "Connessione al backend",
                ApiAddressLabel = "Indirizzo API",
                LanguageLabel = "Lingua",
                NavigationHeading = "Navigazione",
                ActionsHeading = "Azioni disponibili",
                Settings = (ManagementSettings?)new ManagementSettings("http://localhost:5001/api", "it")
            },
            new
            {
                viewModel.LocaleIndex,
                viewModel.ConnectLabel,
                viewModel.WindowTitle,
                viewModel.ConnectionHeading,
                viewModel.ApiAddressLabel,
                viewModel.LanguageLabel,
                viewModel.NavigationHeading,
                viewModel.ActionsHeading,
                Settings = saveAttempts.LastOrDefault()
            });
    }

    [Fact]
    public async Task LocaleChangeWhileConnectedRefreshesNavigationItemTitles()
    {
        var enDiscovery = new ApiDiscovery(Resource("{}"),
        [
            new SirenLink { Rel = [SirenRelations.Navigation], Href = "/api/v1/messages", Title = "Messages" }
        ]);
        var itDiscovery = new ApiDiscovery(Resource("{}"),
        [
            new SirenLink { Rel = [SirenRelations.Navigation], Href = "/api/v1/messages", Title = "Messaggi" }
        ]);
        var apiClient = CreateApi();
#pragma warning disable xUnit1051
        apiClient.DiscoverAsync(default!, default!).ReturnsForAnyArgs(call =>
            call.ArgAt<string>(1) == "it" ? itDiscovery : enDiscovery);
#pragma warning restore xUnit1051
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.Locale = "it";
        // Task.Delay(0) is sufficient here because DiscoverAsync is stubbed to return synchronously.
        await Task.Delay(0, TestContext.Current.CancellationToken);

        Assert.Equal("Messaggi", viewModel.NavigationItems.Single().Title);
    }

    public static TheoryData<Exception, string> NavigationRefreshFailures => new()
    {
        { new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden), "Non hai l'autorizzazione per eseguire questa operazione." },
        { new HttpRequestException(), "Il servizio di rete non è disponibile" },
        { new UriFormatException(), "Si è verificato un problema." },
        { new JsonException(), "Si è verificato un problema." }
    };

    [Theory]
    [MemberData(nameof(NavigationRefreshFailures))]
    public async Task LocaleChangeWhileConnectedReportsStatusOnRefreshFailure(Exception failure, string expectedMessage)
    {
        var enDiscovery = new ApiDiscovery(Resource("{}"),
        [
            new SirenLink { Rel = [SirenRelations.Navigation], Href = "/api/v1/messages", Title = "Messages" }
        ]);
        var apiClient = CreateApi();
#pragma warning disable xUnit1051
        apiClient.DiscoverAsync(default!, default!).ReturnsForAnyArgs(call =>
            call.ArgAt<string>(1) == "en"
                ? Task.FromResult(enDiscovery)
                : Task.FromException<ApiDiscovery>(failure));
#pragma warning restore xUnit1051
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.Locale = "it";
        await Task.Delay(0, TestContext.Current.CancellationToken);

        Assert.Equal(expectedMessage, viewModel.StatusMessage);
    }

    [Theory]
    [InlineData("it", 0, "en")]
    [InlineData("en", 1, "it")]
    public void LocaleIndexUpdatesTheSelectedLocale(string initialLocale, int localeIndex, string expectedLocale)
    {
        var viewModel = CreateViewModel(
            CreateApi(),
            CreateSettingsStore(),
            new ManagementSettings(Locale: initialLocale));

        viewModel.LocaleIndex = localeIndex;

        Assert.Equal(expectedLocale, viewModel.Locale);
    }

    [Theory]
    [InlineData("errors.validation", "The request contains invalid values.")]
    [InlineData("errors.unauthorized", "Sign in to continue.")]
    [InlineData("errors.forbidden", "You are not allowed to perform this action.")]
    [InlineData("errors.notFound", "The requested information could not be found.")]
    [InlineData("errors.conflict", "This change conflicts with the current data.")]
    [InlineData("errors.requestFailed", "The request could not be completed.")]
    [InlineData("errors.serviceUnavailable", "The service is temporarily unavailable.")]
    [InlineData("errors.internalServerError", "An unexpected server error occurred.")]
    [InlineData("http.invalid", "The request could not be completed.")]
    [InlineData("http.400", "The request could not be completed.")]
    [InlineData("http.401", "Sign in to continue.")]
    [InlineData("http.403", "You are not allowed to perform this action.")]
    [InlineData("http.409", "This change conflicts with the current data.")]
    [InlineData("http.503", "The service is temporarily unavailable.")]
    [InlineData("http.500", "An unexpected server error occurred.")]
    [InlineData("http.999", "The request could not be completed.")]
    public async Task ConnectAsyncLocalizesApiErrorCodes(string errorCode, string expectedMessage)
    {
        var apiClient = ApiFailingDiscovery(new ManagementApiException(errorCode, HttpStatusCode.BadRequest));
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(expectedMessage, viewModel.StatusMessage);
    }

    [Fact]
    public void LocaleChangeReportsSettingsWriteFailure()
    {
        var settingsStore = SettingsStoreFailingWith(new IOException());
        var viewModel = CreateViewModel(CreateApi(), settingsStore);

        viewModel.Locale = "it";

        Assert.Equal("Impossibile salvare le impostazioni di gestione.", viewModel.StatusMessage);
    }

    [Fact]
    public void ResourceWithoutDisplayPropertiesUsesSafeFallbackText()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());

        Assert.Equal(
            new
            {
                WindowTitle = "Sci-Fi LARP Network",
                ResourceTitle = "Network workspace",
                ResourceSummary = "This service has not advertised any navigation destinations.",
                HasAvailableActions = false
            },
            new
            {
                viewModel.WindowTitle,
                viewModel.ResourceTitle,
                viewModel.ResourceSummary,
                viewModel.HasAvailableActions
            });
    }

    [Fact]
    public async Task CommandsCannotRunWhileConnectionIsInProgress()
    {
        var completion = new TaskCompletionSource<ApiDiscovery>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var apiClient = ApiDiscovering(completion.Task);
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());

        var runningConnection = viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(
            new { CanConnect = false, CanOpenResource = false },
            new
            {
                CanConnect = viewModel.ConnectCommand.CanExecute(null),
                CanOpenResource = viewModel.OpenResourceCommand.CanExecute(null)
            });
        completion.SetResult(new ApiDiscovery(Resource("{}"), []));
        await runningConnection;
    }

    [Fact]
    public async Task ConnectCommandCanRunAgainAfterConnectionCompletes()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.True(viewModel.ConnectCommand.CanExecute(null));
    }

    [Fact]
    public async Task SignInCommandClearsPasswordAndDoesNotPersistSessionCredentials()
    {
        var apiClient = CreateApi();
        var submittedPasswords = RecordSubmittedPasswords(apiClient);
        var settingsStore = CreateSettingsStore();
        var saveAttempts = RecordSaveAttempts(settingsStore);
        var viewModel = CreateViewModel(apiClient, settingsStore);
        viewModel.UserName = "operator";
        viewModel.Password = "a-long-local-password";

        await viewModel.SignInCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                IsAuthenticated = true,
                Password = string.Empty,
                SubmittedPassword = "a-long-local-password",
                SavedSettings = (ManagementSettings?)null
            },
            new
            {
                viewModel.IsAuthenticated,
                viewModel.Password,
                SubmittedPassword = submittedPasswords.LastOrDefault() ?? string.Empty,
                SavedSettings = saveAttempts.LastOrDefault()
            });
    }

    [Fact]
    public async Task SignInNamesTheSignedInAdministrator()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());
        viewModel.UserName = "operator";

        await viewModel.SignInCommand.ExecuteAsync();

        Assert.Equal("Administrator: operator", viewModel.SignedInAccountLabel);
    }

    [Fact]
    public void ConnectButtonReadsConnectBeforeConnecting()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());

        Assert.Equal("Connect", viewModel.ConnectLabel);
    }

    [Fact]
    public async Task ConnectButtonReadsReconnectAfterConnecting()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("Reconnect", viewModel.ConnectLabel);
    }

    [Fact]
    public async Task ConnectButtonReadsConnectAgainAfterAFailedConnect()
    {
        var apiClient = CreateApi();
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.ApiBaseUrl = "not a url";

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("Connect", viewModel.ConnectLabel);
    }

    [Fact]
    public async Task ConnectButtonReadsConnectAgainAfterSigningOut()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());
        await viewModel.SignInCommand.ExecuteAsync();
        await viewModel.ConnectCommand.ExecuteAsync();

        await viewModel.SignOutCommand.ExecuteAsync();

        Assert.Equal("Connect", viewModel.ConnectLabel);
    }

    [Fact]
    public async Task ReconnectFollowsTheLocale()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.Locale = "it";

        Assert.Equal("Riconnetti", viewModel.ConnectLabel);
    }

    [Fact]
    public async Task SignedInAdministratorFollowsTheLocale()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());
        viewModel.UserName = "operator";
        await viewModel.SignInCommand.ExecuteAsync();

        viewModel.Locale = "it";

        Assert.Equal("Amministratore: operator", viewModel.SignedInAccountLabel);
    }

    [Fact]
    public async Task CredentialBearingApiAddressIsNotSaved()
    {
        var settingsStore = CreateSettingsStore();
        var viewModel = CreateViewModel(CreateApi(), settingsStore);
        viewModel.ApiBaseUrl = "http://user:secret@localhost:5000/api";

        await viewModel.ConnectCommand.ExecuteAsync();

        settingsStore.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [Fact]
    public void CredentialBearingApiAddressShowsLocalizedValidationErrorOnLocaleChange()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());
        viewModel.ApiBaseUrl = "http://user:secret@localhost:5000/api";

        viewModel.Locale = "it";

        Assert.Equal("Inserisci un valore valido.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ExpiredSessionClearsAuthenticatedUiState()
    {
        var apiClient = ApiFailingResource(new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized));
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());
        await viewModel.SignInCommand.ExecuteAsync();
        viewModel.NavigationItems.Add(new NavigationItem("Messages", "/api/v1/messages"));

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal(
            new { IsAuthenticated = false, NavigationCount = 0, Status = "Sign in to continue." },
            new
            {
                viewModel.IsAuthenticated,
                NavigationCount = viewModel.NavigationItems.Count,
                Status = viewModel.StatusMessage
            });
    }

    [Fact]
    public async Task SignOutClearsSessionAndProtectedNavigation()
    {
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());
        await viewModel.SignInCommand.ExecuteAsync();
        viewModel.NavigationItems.Add(new NavigationItem("Accounts", "/api/v1/admin/accounts"));
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        await viewModel.SignOutCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                IsAuthenticated = false,
                NavigationCount = 0,
                SelectedNavigationItem = (NavigationItem?)null
            },
            new
            {
                viewModel.IsAuthenticated,
                NavigationCount = viewModel.NavigationItems.Count,
                SelectedNavigationItem = (NavigationItem?)viewModel.SelectedNavigationItem
            });
    }

    [Fact]
    public async Task OpenResourceCommandDoesNothingWithoutSelection()
    {
        var apiClient = CreateApi();
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());

        await viewModel.OpenResourceCommand.ExecuteAsync();

        _ = apiClient.DidNotReceiveWithAnyArgs().GetResourceAsync(default!, default!, default!, TestContext.Current.CancellationToken);
    }

    public static TheoryData<Exception, string> SignInFailures => new()
    {
        { new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized), "Sign in to continue." },
        { new HttpRequestException(), "The network service is unavailable" },
        { new UriFormatException(), "Enter a valid value." },
        { new JsonException(), "Something went wrong." }
    };

    [Theory]
    [MemberData(nameof(SignInFailures))]
    public async Task SignInFailureIsReportedAsLocalizedStatus(Exception failure, string expectedMessage)
    {
        var viewModel = CreateViewModel(ApiFailingSignIn(failure), CreateSettingsStore());

        await viewModel.SignInCommand.ExecuteAsync();

        Assert.Equal(expectedMessage, viewModel.StatusMessage);
    }

    public static TheoryData<Exception, string> SignOutFailures => new()
    {
        { new ManagementApiException("errors.serviceUnavailable", HttpStatusCode.ServiceUnavailable), "The service is temporarily unavailable." },
        { new HttpRequestException(), "The network service is unavailable" }
    };

    [Theory]
    [MemberData(nameof(SignOutFailures))]
    public async Task SignOutFailureIsReportedAsLocalizedStatus(Exception failure, string expectedMessage)
    {
        var viewModel = CreateViewModel(ApiFailingSignOut(failure), CreateSettingsStore());
        await viewModel.SignInCommand.ExecuteAsync();

        await viewModel.SignOutCommand.ExecuteAsync();

        Assert.Equal(expectedMessage, viewModel.StatusMessage);
    }

    [Fact]
    public async Task SignOutFailureStillClearsLocalSession()
    {
        var viewModel = CreateViewModel(ApiFailingSignOut(new HttpRequestException()), CreateSettingsStore());
        await viewModel.SignInCommand.ExecuteAsync();

        await viewModel.SignOutCommand.ExecuteAsync();

        Assert.False(viewModel.IsAuthenticated);
    }

    public static TheoryData<Exception, string> OpenResourceFailures => new()
    {
        { new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden), "You are not allowed to perform this action." },
        { new HttpRequestException(), "The network service is unavailable" },
        { new UriFormatException(), "Enter a valid value." },
        { new InvalidOperationException(), "This action uses fields or a request format this client does not support." },
        { new JsonException(), "Something went wrong." }
    };

    [Theory]
    [MemberData(nameof(OpenResourceFailures))]
    public async Task OpenResourceFailureIsReportedAsLocalizedStatus(Exception failure, string expectedMessage)
    {
        var viewModel = CreateViewModel(ApiFailingResource(failure), CreateSettingsStore());
        viewModel.NavigationItems.Add(new NavigationItem("Messages", "/api/v1/messages"));

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal(expectedMessage, viewModel.StatusMessage);
    }

    [Fact]
    public async Task ForbiddenResourceKeepsTheSessionSignedIn()
    {
        var apiClient = ApiFailingResource(new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden));
        var viewModel = CreateViewModel(apiClient, CreateSettingsStore());
        await viewModel.SignInCommand.ExecuteAsync();
        viewModel.NavigationItems.Add(new NavigationItem("Accounts", "/api/v1/admin/accounts"));

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.True(viewModel.IsAuthenticated);
    }

    [Fact]
    public async Task ConnectAsyncReportsMalformedDiscoveryResponse()
    {
        var viewModel = CreateViewModel(ApiFailingDiscovery(new JsonException()), CreateSettingsStore());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("Something went wrong.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ConnectAsyncReportsDeniedSettingsAccess()
    {
        var settingsStore = SettingsStoreFailingWith(new UnauthorizedAccessException());
        var viewModel = CreateViewModel(CreateApi(), settingsStore);

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal("Management settings could not be saved.", viewModel.StatusMessage);
    }

    [Fact]
    public void LocaleChangeReportsDeniedSettingsAccess()
    {
        var settingsStore = SettingsStoreFailingWith(new UnauthorizedAccessException());
        var viewModel = CreateViewModel(CreateApi(), settingsStore);

        viewModel.Locale = "it";

        Assert.Equal("Impossibile salvare le impostazioni di gestione.", viewModel.StatusMessage);
    }

    [Fact]
    public void UnexpectedCommandFailureIsReportedAsGenericError()
    {
        var viewModel = CreateViewModel(ApiFailingSignIn(new NotSupportedException()), CreateSettingsStore());

        ((System.Windows.Input.ICommand)viewModel.SignInCommand).Execute(null);

        Assert.Equal("Something went wrong.", viewModel.StatusMessage);
    }

    public static TheoryData<string, Action<MainWindowViewModel>> UnchangedAssignments => new()
    {
        { nameof(MainWindowViewModel.ApiBaseUrl), viewModel => viewModel.ApiBaseUrl = viewModel.ApiBaseUrl },
        { nameof(MainWindowViewModel.Locale), viewModel => viewModel.Locale = viewModel.Locale },
        { nameof(MainWindowViewModel.SelectedNavigationItem), viewModel => viewModel.SelectedNavigationItem = viewModel.SelectedNavigationItem },
        { nameof(MainWindowViewModel.UserName), viewModel => viewModel.UserName = viewModel.UserName },
        { nameof(MainWindowViewModel.Password), viewModel => viewModel.Password = viewModel.Password }
    };

    [Theory]
    [MemberData(nameof(UnchangedAssignments))]
    public void AssigningTheCurrentValueRaisesNoPropertyChange(string propertyName, Action<MainWindowViewModel> assign)
    {
        _ = propertyName;
        var viewModel = CreateViewModel(CreateApi(), CreateSettingsStore());
        var raised = new List<string?>();
        viewModel.PropertyChanged += (_, args) => raised.Add(args.PropertyName);

        assign(viewModel);

        Assert.Empty(raised);
    }

    private static MainWindowViewModel CreateViewModel(
        IManagementApiClient apiClient,
        IManagementSettingsStore settingsStore,
        ManagementSettings? settings = null) =>
        new(apiClient, settingsStore, new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(), settings ?? new ManagementSettings());

    private static SirenEntity Resource(string properties, IReadOnlyList<SirenAction>? actions = null) =>
        new()
        {
            Class = ["resource"],
            Properties = JsonDocument.Parse(properties).RootElement.Clone(),
            Entities = [],
            Actions = actions
        };

    private static IManagementApiClient CreateApi()
    {
        var api = ManagementApiSubstitute.Create();
        api.SignInAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(call => new ManagementSession(call.ArgAt<string>(1), "administrator", DateTimeOffset.UtcNow.AddHours(8)));
        api.RenewSessionAsync(default!, default!)
            .ReturnsForAnyArgs(_ => new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(8)));
        api.DiscoverAsync(default!, default!).ReturnsForAnyArgs(new ApiDiscovery(Resource("{}"), []));
        ReturnResource(api, Resource("{}"));
        return api;
    }

    private static void ReturnResource(IManagementApiClient api, SirenEntity resource)
    {
        api.GetResourceAsync(default!, default!, default!).ReturnsForAnyArgs(resource);
        api.SubmitActionAsync(default!, default!, default, default!).ReturnsForAnyArgs(resource);
    }

    private static IManagementApiClient ApiFailingSignIn(Exception failure)
    {
        var api = CreateApi();
        api.SignInAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromException<ManagementSession>(failure));
        return api;
    }

    private static IManagementApiClient ApiFailingSignOut(Exception failure)
    {
        var api = CreateApi();
        api.SignOutAsync(default!, default!).ReturnsForAnyArgs(Task.FromException(failure));
        return api;
    }

    private static IManagementApiClient ApiFailingDiscovery(Exception failure) =>
        ApiDiscovering(Task.FromException<ApiDiscovery>(failure));

    private static IManagementApiClient ApiDiscovering(Task<ApiDiscovery> discovery)
    {
        var api = CreateApi();
        api.DiscoverAsync(default!, default!).ReturnsForAnyArgs(discovery);
        return api;
    }

    private static IManagementApiClient ApiFailingResource(Exception failure)
    {
        var api = CreateApi();
        api.GetResourceAsync(default!, default!, default!).ReturnsForAnyArgs(Task.FromException<SirenEntity>(failure));
        return api;
    }

    private static IManagementSettingsStore CreateSettingsStore()
    {
        var store = Substitute.For<IManagementSettingsStore>();
        store.Load().Returns(_ => new ManagementSettings());
        return store;
    }

    private static IManagementSettingsStore SettingsStoreFailingWith(Exception failure)
    {
        var store = CreateSettingsStore();
        store.WhenForAnyArgs(substitute => substitute.Save(default!)).Do(_ => throw failure);
        return store;
    }

    private static List<ManagementSettings> RecordSaveAttempts(IManagementSettingsStore store)
    {
        var attempts = new List<ManagementSettings>();
        store.Save(Arg.Do<ManagementSettings>(attempts.Add));
        return attempts;
    }

    private static List<string> RecordOpenedHrefs(IManagementApiClient api)
    {
        var hrefs = new List<string>();
        api.GetResourceAsync(Arg.Any<string>(), Arg.Do<string>(hrefs.Add), Arg.Any<string>(), Arg.Any<CancellationToken>());
        return hrefs;
    }

    private static List<string> RecordSubmittedPasswords(IManagementApiClient api)
    {
        var passwords = new List<string>();
        api.SignInAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Do<string>(passwords.Add), Arg.Any<string>(), Arg.Any<CancellationToken>());
        return passwords;
    }
}
