using System.Net;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Encryption.EncryptionTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Encryption;

/// <summary>Encryption requests and their approval on the Computer screen (WEBFORM-22).</summary>
[Collection("Encryption database")]
public sealed class EncryptionRequestApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string Relation = "urn:scifilarnetwork:rels:computer";
    private const int Lifetime = 300;

    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    private readonly EncryptionTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HomeOffersTheComputerToACharacterWithAccessCybersecurity()
    {
        var vex = await data.HelperAsync();

        Assert.Equal(ComputerPath, await ComputerLinkAsync(vex));
    }

    [Fact]
    public async Task HomeDoesNotOfferTheComputerWithoutTheSkill()
    {
        var kira = await data.Characters.SignedInAsync();

        Assert.Null(await ComputerLinkAsync(kira));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "/encryption-requests")]
    [InlineData("POST", "/encryption-requests/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01/approval")]
    public async Task CharacterWithoutTheSkillIsRefused(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        object? payload = path switch
        {
            "" => null,
            "/encryption-requests" => new { code = "ABC234" },
            _ => new { requestId = Guid.NewGuid() }
        };

        using var response = await data.Characters.SendAsync(kira, new HttpMethod(method), $"{ComputerPath}{path}", payload);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task RequestCodeHasSixCharactersOfTheCardAlphabet()
    {
        var (_, request) = await FileRequestAsync();

        Assert.Matches("^[2-9A-HJ-NP-Z]{6}$", request.Code);
    }

    [Fact]
    public async Task RequestLastsFiveMinutes()
    {
        var (kira, request) = await FileRequestAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(Lifetime));

        Assert.Equal(("open", "expired"), (request.State, (await data.CheckAsync(kira, request.Id)).State));
    }

    [Fact]
    public async Task RequestForAnUnknownFileIsNotFound()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.PostAsync(kira, $"{StoragePath}/files/{Guid.NewGuid():D}/encryption-requests");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RequestOfAnotherCharacterIsNotFound()
    {
        var (_, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();

        using var response = await data.Characters.SendAsync(vex, HttpMethod.Get, $"{RequestsPath}/{request.Id:D}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task HelperSeesTheInboxNameTheKindAndTheirLevel()
    {
        var (_, request) = await FileRequestAsync();
        var vex = await data.HelperAsync(level: 3);

        var opened = await ReadAsync(await data.OpenAsync(vex, request.Code));

        Assert.Equal(("kira", "file", 3),
            (opened.Property("ownerInboxName").GetString(), opened.Property("itemKind").GetString(),
                opened.Property("level").GetInt32()));
    }

    [Fact]
    public async Task HelperIsNeverToldTheOwnersCharacterName()
    {
        var owner = await data.Characters.SignedInAsync("Zedekiah", "shadow");
        var request = await data.RequestAsync(owner, await data.FileAsync(owner));
        var vex = await data.HelperAsync();

        using var response = await data.OpenAsync(vex, request.Code);

        Assert.DoesNotContain("Zedekiah",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OwnerWithoutAnInboxIsNotNamed()
    {
        var owner = await data.Characters.SignedInAsync(inbox: null);
        var request = await data.RequestAsync(owner, await data.FolderAsync(owner));
        var vex = await data.HelperAsync();

        var opened = await ReadAsync(await data.OpenAsync(vex, request.Code));

        Assert.Equal((false, "folder"),
            (opened.Root.GetProperty("properties").TryGetProperty("ownerInboxName", out _), opened.Property("itemKind").GetString()));
    }

    [Fact]
    public async Task CodeIsMatchedWithoutRegardToCase()
    {
        var (_, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();

        using var response = await data.OpenAsync(vex, $" {request.Code.ToLowerInvariant()} ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("ZZZZZZ")]
    [InlineData("not a code")]
    [InlineData("")]
    public async Task UnknownCodeIsNotRecognised(string code)
    {
        var vex = await data.HelperAsync();

        using var response = await data.OpenAsync(vex, code);

        Assert.Equal(UnknownCode, await ErrorAsync(response));
    }

    [Fact]
    public async Task FirstOpeningStartsTheTimeAgainOnce()
    {
        var (kira, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(100));
        using var first = await data.OpenAsync(vex, request.Code);
        var afterFirst = await SecondsLeftAsync(kira, request);
        factory.Clock.Advance(TimeSpan.FromSeconds(100));
        using var second = await data.OpenAsync(vex, request.Code);

        Assert.Equal((Lifetime, Lifetime - 100), (Near(afterFirst), Near(await SecondsLeftAsync(kira, request) + 100) - 100));
    }

    [Fact]
    public async Task ApprovalStartsTheTimeAgain()
    {
        var (kira, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(200));
        using var approval = await data.ApproveAsync(vex, request.Id);

        Assert.Equal(Lifetime, Near(await SecondsLeftAsync(kira, request)));
    }

    [Fact]
    public async Task ApprovalGivesTheHelpersLevelAndSavesNothingOnTheItem()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.HelperAsync(level: 2);
        var file = await data.FileAsync(kira);

        var approved = await data.ApprovedAsync(kira, vex, file);

        Assert.Equal(("approved", 2, 0), (approved.State, approved.Level, await data.LevelAsync(kira, file)));
    }

    [Fact]
    public async Task ApprovalRecordsTheHelperAndTheOwner()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.HelperAsync();

        var approved = await data.ApprovedAsync(kira, vex, await data.FileAsync(kira));

        var recorded = Assert.Single(await data.EventsAsync<EncryptionRequestApproved>(approved.Id));
        Assert.Equal((vex.Summary.CharacterId, kira.Summary.CharacterId), (recorded.HelperCharacterId, recorded.OwnerCharacterId));
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("cancelled")]
    [InlineData("approved")]
    [InlineData("used")]
    [InlineData("ownerSignedOut")]
    public async Task RequestThatIsOverIsRefusedToAHelper(string how)
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.HelperAsync();
        var file = await data.FileAsync(kira);
        var request = await data.RequestAsync(kira, file);
        await EndAsync(how, kira, vex, file, request);

        using var opened = await data.OpenAsync(vex, request.Code);
        using var approved = await data.ApproveAsync(vex, request.Id);

        Assert.Equal((Expired, Expired), (await ErrorAsync(opened), await ErrorAsync(approved)));
    }

    [Fact]
    public async Task RequestFromAnotherNetworkIsRefusedAndStaysValid()
    {
        var (_, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();
        var elsewhere = await data.Characters.SignedInElsewhereAsync(vex, "dock");
        using var opened = await data.OpenAsync(elsewhere, request.Code);
        using var approved = await data.ApproveAsync(elsewhere, request.Id);

        using var valid = await data.ApproveAsync(vex, request.Id);

        Assert.Equal((Expired, Expired, HttpStatusCode.OK),
            (await ErrorAsync(opened), await ErrorAsync(approved), valid.StatusCode));
    }

    [Fact]
    public async Task RepeatedApprovalAnswersTheFirstLevelAfterTheItemWasEncrypted()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.HelperAsync();
        var file = await data.FileAsync(kira);
        var request = await data.RequestAsync(kira, file);
        var requestId = Guid.NewGuid();
        using var first = await data.ApproveAsync(vex, request.Id, requestId);
        using var confirmed = await data.ConfirmAsync(kira, file, await data.CheckAsync(kira, request.Id));
        await data.TeachAsync(vex, level: 3);

        var repeated = await ReadAsync(await data.ApproveAsync(vex, request.Id, requestId));

        Assert.Equal((HttpStatusCode.OK, 1), (confirmed.StatusCode, repeated.Property("level").GetInt32()));
    }

    [Fact]
    public async Task RepeatedApprovalAnswersAfterTheRequestExpired()
    {
        var (_, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();
        var requestId = Guid.NewGuid();
        using var first = await data.ApproveAsync(vex, request.Id, requestId);
        factory.Clock.Advance(TimeSpan.FromSeconds(Lifetime));

        using var repeated = await data.ApproveAsync(vex, request.Id, requestId);

        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
    }

    [Fact]
    public async Task RepeatedApprovalRecordsNothingMoreAndLeavesTheTime()
    {
        var (kira, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();
        var requestId = Guid.NewGuid();
        using var first = await data.ApproveAsync(vex, request.Id, requestId);
        factory.Clock.Advance(TimeSpan.FromSeconds(100));

        using var repeated = await data.ApproveAsync(vex, request.Id, requestId);

        Assert.Equal((1, Lifetime - 100), ((await data.EventsAsync<EncryptionRequestApproved>(request.Id)).Count,
            Near(await SecondsLeftAsync(kira, request) + 100) - 100));
    }

    [Fact]
    public async Task AnotherHelperCannotApproveAnApprovedRequest()
    {
        var (_, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();
        var jon = await data.HelperAsync("Jon", "jon");
        var requestId = Guid.NewGuid();
        using var first = await data.ApproveAsync(vex, request.Id, requestId);

        using var second = await data.ApproveAsync(jon, request.Id, requestId);

        Assert.Equal(Expired, await ErrorAsync(second));
    }

    [Fact]
    public async Task OfTwoApprovalsAtTheSameMomentOneIsRecorded()
    {
        var (_, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();
        var jon = await data.HelperAsync("Jon", "jon");

        var answers = await Task.WhenAll(data.ApproveAsync(vex, request.Id), data.ApproveAsync(jon, request.Id));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Gone], answers.Select(answer => answer.StatusCode).Order());
    }

    [Fact]
    public async Task CancellationAtTheMomentOfAnApprovalStillEndsTheRequest()
    {
        var (kira, request) = await FileRequestAsync();
        var vex = await data.HelperAsync();

        var answers = await Task.WhenAll(data.ApproveAsync(vex, request.Id), data.CancelAsync(kira, request.Id));

        var recorded = (await data.EventsAsync<EncryptionRequestApproved>(request.Id)).Count;
        Assert.Equal(("cancelled", answers[0].StatusCode == HttpStatusCode.OK ? 1 : 0),
            ((await data.CheckAsync(kira, request.Id)).State, recorded));
    }

    [Fact]
    public async Task OwnerWithTheSkillApprovesTheirOwnRequest()
    {
        var kira = await data.HelperAsync("Kira", "kira", level: 2);
        var request = await data.RequestAsync(kira, await data.FileAsync(kira));
        var requestId = Guid.NewGuid();
        using var approval = await data.ApproveAsync(kira, request.Id, requestId);
        using var repeated = await data.ApproveAsync(kira, request.Id, requestId);

        Assert.Equal((2, HttpStatusCode.OK, "approved", 1),
            (request.OwnLevel, repeated.StatusCode, (await data.CheckAsync(kira, request.Id)).State,
                (await data.EventsAsync<EncryptionRequestApproved>(request.Id)).Count));
    }

    [Fact]
    public async Task OwnerWithoutTheSkillIsNotOfferedTheirOwnApproval()
    {
        var (kira, request) = await FileRequestAsync();

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, $"{RequestsPath}/{request.Id:D}");

        Assert.Equal(["cancel-encryption-request"], (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task EveryRequestGetsItsOwnCode()
    {
        var kira = await data.Characters.SignedInAsync();
        var file = await data.FileAsync(kira);
        var codes = new HashSet<string>();
        for (var count = 0; count < 5; count++)
        {
            codes.Add((await data.RequestAsync(kira, file)).Code);
        }

        Assert.Equal(5, codes.Count);
    }

    private async Task<(SignedInCharacter Owner, RequestSnapshot Request)> FileRequestAsync()
    {
        var kira = await data.Characters.SignedInAsync();
        return (kira, await data.RequestAsync(kira, await data.FileAsync(kira)));
    }

    private async Task EndAsync(string how, SignedInCharacter owner, SignedInCharacter helper, ItemSnapshot file,
        RequestSnapshot request)
    {
        switch (how)
        {
            case "expired":
                factory.Clock.Advance(TimeSpan.FromSeconds(Lifetime));
                return;
            case "cancelled":
                using (await data.CancelAsync(owner, request.Id))
                {
                    return;
                }

            case "ownerSignedOut":
                using (await data.Characters.SendAsync(owner, HttpMethod.Delete, "/local/api/v1/device/character-session"))
                {
                    return;
                }

            default:
                using (await data.ApproveAsync(helper, request.Id))
                {
                    if (how == "used")
                    {
                        using var confirmed = await data.ConfirmAsync(owner, file, await data.CheckAsync(owner, request.Id));
                    }

                    return;
                }
        }
    }

    private async Task<int> SecondsLeftAsync(SignedInCharacter owner, RequestSnapshot request) =>
        (await data.CheckAsync(owner, request.Id)).SecondsLeft;

    /// <summary>The test clock runs on between two requests, so a value just under the full time counts as the full time.</summary>
    private static int Near(int seconds) => seconds is > Lifetime - 30 and <= Lifetime ? Lifetime : seconds;

    private async Task<string?> ComputerLinkAsync(SignedInCharacter character)
    {
        using var response = await data.Characters.SendAsync(character, HttpMethod.Get, "/local/api/v1/device/character-session");
        return (await ReadAsync(response)).LinkHref(Relation);
    }
}
