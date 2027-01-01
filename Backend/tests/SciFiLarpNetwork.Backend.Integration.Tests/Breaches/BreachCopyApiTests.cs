using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Messages;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Choosing a datapad in a breach, and the copies it takes (SPEC-68).</summary>
[Collection("Breaches database")]
public sealed class BreachCopyApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachTestData _data = new(factory);
    private readonly DatapadReaderTestData _datapads = new(factory);
    private readonly MessageTestData _library = new(factory);

    private SignedInCharacter _hacker = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _hacker = await _data.BreachedAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task BreachStartsWithNoDatapad()
    {
        Assert.Null(await ChosenNameAsync());
    }

    [Fact]
    public async Task BreachRemembersTheDatapadOfATypedCode()
    {
        var datapad = await _datapads.ReadWriteAsync();
        await ChooseAsync(DatapadReaderTestData.Code);

        Assert.Equal(datapad.Name, await ChosenNameAsync());
    }

    [Fact]
    public async Task BreachRemembersTheDatapadOfAScannedCard()
    {
        var datapad = await _datapads.ReadWriteAsync();
        await ChooseAsync((await _datapads.CardAsync(datapad)).QrCode);

        Assert.Equal(datapad.Name, await ChosenNameAsync());
    }

    [Fact]
    public async Task NewBreachStartsWithNoDatapad()
    {
        await _datapads.ReadWriteAsync();
        await ChooseAsync(DatapadReaderTestData.Code);
        await _data.LeaveAsync(_hacker);
        _hacker = await _data.IdentifiedAsync(_hacker, await OwnNetworkAsync());

        Assert.Null(await ChosenNameAsync());
    }

    [Fact]
    public async Task UnknownCodeChoosesNothing()
    {
        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.codeNotRecognized"), await ChooseRefusalAsync("WRONG1"));
    }

    [Fact]
    public async Task WrongCodesAreLimitedAsInTheReader()
    {
        for (var index = 0; index < 10; index++)
        {
            await ChooseRefusalAsync($"WRONG{index}");
        }

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManyAccessCodeAttempts"),
            await ChooseRefusalAsync("WRONGX"));
    }

    [Fact]
    public async Task GoodCopyArrivesInTheTopFolder()
    {
        var datapad = await ChosenAsync();
        await CopiedAsync(factory.StolenSources.Add());

        var file = Assert.Single((await StoredAsync(datapad)).Files);
        Assert.Equal(("Orders", null, 0), (file.Title, file.ParentFolderId, file.EncryptionLevel));
    }

    [Fact]
    public async Task CopyKeepsItsPictures()
    {
        var datapad = await ChosenAsync();
        var picture = await _library.UploadPictureAsync();
        await CopiedAsync(factory.StolenSources.Add(body: $"![Map](media:{picture.MediaId:D})", mediaIds: picture.MediaId));

        var fileId = Assert.Single((await StoredAsync(datapad)).Files).FileId;
        var file = await _datapads.Datapads.Tree.GetFileAsync(datapad.DatapadId, fileId, DatapadTestData.Token);
        Assert.Equal([picture.MediaId], file!.Media.Select(media => media.MediaId));
    }

    [Fact]
    public async Task SecondCopyOfATitleGetsANumber()
    {
        var datapad = await ChosenAsync();
        var source = factory.StolenSources.Add();
        await CopiedAsync(source);
        await CopiedAsync(source);

        Assert.Equal(["Orders", "Orders (2)"], (await StoredAsync(datapad)).Files.Select(file => file.Title).Order());
    }

    [Fact]
    public async Task CopySentAgainMakesNoSecondCopy()
    {
        var datapad = await ChosenAsync();
        var (source, requestId) = (factory.StolenSources.Add(), Guid.NewGuid());
        await CopiedAsync(source, requestId);
        await CopiedAsync(source, requestId);

        Assert.Single((await StoredAsync(datapad)).Files);
    }

    [Fact]
    public async Task RequestIdUsedForAnotherSourceIsRefused()
    {
        await ChosenAsync();
        var requestId = Guid.NewGuid();
        await CopiedAsync(factory.StolenSources.Add(), requestId);

        Assert.Equal("errors.requestIdInUse", (await CopyRefusalAsync(factory.StolenSources.Add(), requestId)).Code);
    }

    [Fact]
    public async Task LockedSourceIsMissing()
    {
        await ChosenAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await CopyRefusalAsync(factory.StolenSources.Add(isOpen: false))).Status);
    }

    [Fact]
    public async Task CopyWithoutADatapadIsRefused()
    {
        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Gone, "errors.datapadNoLongerWorks"),
            await CopyRefusalAsync(factory.StolenSources.Add()));
    }

    [Fact]
    public async Task ReadOnlyDatapadTakesNoCopy()
    {
        await _datapads.DatapadAsync();
        await ChooseAsync(DatapadReaderTestData.Code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.datapadReadOnly"),
            await CopyRefusalAsync(factory.StolenSources.Add()));
    }

    [Fact]
    public async Task EncryptedDatapadTakesNoCopy()
    {
        await _datapads.ReadWriteAsync(hackingDifficulty: 1);
        await ChooseAsync(DatapadReaderTestData.Code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.datapadEncrypted"),
            await CopyRefusalAsync(factory.StolenSources.Add()));
    }

    [Fact]
    public async Task FullDatapadTakesNoCopy()
    {
        var datapad = await ChosenAsync();
        await FillAsync(datapad);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.datapadFull"),
            await CopyRefusalAsync(factory.StolenSources.Add()));
    }

    [Fact]
    public async Task DeactivatedCardTakesNoCopy()
    {
        var card = await _datapads.CardAsync(await _datapads.ReadWriteAsync());
        await ChooseAsync(card.QrCode);
        await _datapads.DeactivateAsync(card);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Gone, "errors.datapadNoLongerWorks"),
            await CopyRefusalAsync(factory.StolenSources.Add()));
    }

    [Fact]
    public async Task ChangedAccessCodeTakesNoCopy()
    {
        await _datapads.ChangeAsync(await ChosenAsync(), accessCode: "XYZ789");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Gone, "errors.datapadNoLongerWorks"),
            await CopyRefusalAsync(factory.StolenSources.Add()));
    }

    /// <summary>Adds as many folders as a datapad can hold.</summary>
    private async Task FillAsync(DatapadDetails datapad)
    {
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.Append(datapad.DatapadId, Enumerable.Range(0, ContentTree.MaximumNodes).Select(index =>
            new DatapadFolderAdded(datapad.DatapadId, Guid.NewGuid(), null, $"Folder {index}",
                ContentTree.Normalize($"Folder {index}"), 0, factory.Clock.GetUtcNow())));
        await session.SaveChangesAsync(DatapadTestData.Token);
    }

    private async Task<DatapadDetails> ChosenAsync()
    {
        var datapad = await _datapads.ReadWriteAsync();
        await ChooseAsync(DatapadReaderTestData.Code);
        return datapad;
    }

    private async Task ChooseAsync(string code)
    {
        using var response = await SendChoiceAsync(code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<ErrorSnapshot> ChooseRefusalAsync(string code)
    {
        using var response = await SendChoiceAsync(code);
        return await ErrorAsync(response);
    }

    private Task<HttpResponseMessage> SendChoiceAsync(string accessCode) =>
        _data.SendAsync(_hacker, HttpMethod.Post, $"{BreachTestData.BreachPath}/datapad", new { accessCode });

    private async Task<string?> ChosenNameAsync()
    {
        using var response = await _data.SendAsync(_hacker, HttpMethod.Get, BreachTestData.BreachPath);
        return (await ReadAsync(response)).Root.GetProperty("properties").TryGetProperty("datapadName", out var name)
            ? name.GetString()
            : null;
    }

    private async Task CopiedAsync(Guid sourceId, Guid? requestId = null)
    {
        using var response = await SendCopyAsync(sourceId, requestId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<ErrorSnapshot> CopyRefusalAsync(Guid sourceId, Guid? requestId = null)
    {
        using var response = await SendCopyAsync(sourceId, requestId);
        return await ErrorAsync(response);
    }

    private Task<HttpResponseMessage> SendCopyAsync(Guid sourceId, Guid? requestId) =>
        _data.SendAsync(_hacker, HttpMethod.Post, $"{BreachTestData.BreachPath}/copies",
            new { requestId = requestId ?? Guid.NewGuid(), source = "newsStory", sourceId });

    private async Task<DatapadDetails> StoredAsync(DatapadDetails datapad) =>
        (await _datapads.Datapads.Datapads.GetDatapadAsync(datapad.DatapadId, DatapadTestData.Token))!;

    /// <summary>The network of the first breach, whose device is still in front of the hacker.</summary>
    private Task<Application.Networks.NetworkSummary> OwnNetworkAsync() => _data.FindNetworkAsync("enemy");
}
