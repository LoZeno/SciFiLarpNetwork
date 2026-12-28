using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

[Collection("Datapads database")]
public sealed class DatapadServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly DatapadTestData data = new(factory);

    private static CancellationToken Token => DatapadTestData.Token;

    private IDatapadService Datapads => data.Datapads;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatedDatapadHasItsTrimmedDetailsAndAnEmptyTree()
    {
        var datapadId = Guid.NewGuid();

        var result = await Datapads.CreateDatapadAsync(datapadId,
            new DatapadDefinition("  Captain's log  ", "A battered datapad.", " abc123 ", 2), Token);

        Assert.Equivalent(
            new DatapadDetails(datapadId, "Captain's log", "A battered datapad.", "ABC123", 2, false, false, [], [], 1),
            result.Value, strict: true);
    }

    [Fact]
    public async Task BlankAccessCodeGetsANewValidCode()
    {
        var datapad = await data.DatapadAsync(accessCode: " ");

        Assert.Equal((true, DatapadAccessCodes.NewCodeLength),
            (DatapadAccessCodes.IsValid(datapad.AccessCode), datapad.AccessCode.Length));
    }

    [Fact]
    public async Task RepeatedCreationWithABlankCodeReturnsTheSameDatapad()
    {
        var datapadId = Guid.NewGuid();
        var first = await Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition(accessCode: null), Token);

        var repeated = await Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition(accessCode: null), Token);

        Assert.Equal((DatapadOutcome.Succeeded, first.Value!.AccessCode), (repeated.Outcome, repeated.Value?.AccessCode));
    }

    [Fact]
    public async Task RepeatedCreationWithAnotherAccessIsRefused()
    {
        var datapadId = Guid.NewGuid();
        await Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition(), Token);

        var result = await Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition() with { IsReadWrite = true }, Token);

        Assert.Equal(DatapadOutcome.IdInUse, result.Outcome);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlayersAccessIsChanged(bool isReadWrite)
    {
        var datapad = (await Datapads.CreateDatapadAsync(Guid.NewGuid(),
            DatapadTestData.Definition() with { IsReadWrite = !isReadWrite }, Token)).Value!;

        var result = await Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version,
            DatapadTestData.Definition() with { IsReadWrite = isReadWrite }, Token);

        Assert.Equal(isReadWrite, result.Value!.IsReadWrite);
    }

    [Fact]
    public async Task RepeatedCreationStoresOneDatapad()
    {
        var datapadId = Guid.NewGuid();
        await Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition(), Token);

        await Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition(), Token);

        Assert.Equal(1, (await Datapads.GetDatapadsAsync(new DatapadQuery(null, true, 1), Token)).TotalCount);
    }

    [Fact]
    public async Task SameIdentifierWithOtherDetailsIsRefused()
    {
        var datapadId = Guid.NewGuid();
        await Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition(), Token);

        var result = await Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition("Other"), Token);

        Assert.Equal(DatapadOutcome.IdInUse, result.Outcome);
    }

    [Fact]
    public async Task ConcurrentCopiesOfACreationBothReturnTheDatapad()
    {
        var datapadId = Guid.NewGuid();
        var results = await factory.Clock.RaceAsync(
            () => Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition(), Token),
            () => Datapads.CreateDatapadAsync(datapadId, DatapadTestData.Definition(), Token));

        Assert.Equal([(DatapadOutcome.Succeeded, (Guid?)datapadId), (DatapadOutcome.Succeeded, datapadId)],
            results.Select(result => (result.Outcome, result.Value?.DatapadId)));
    }

    [Fact]
    public async Task EmptyIdentifierIsRefused()
    {
        var result = await Datapads.CreateDatapadAsync(Guid.Empty, DatapadTestData.Definition(), Token);

        Assert.Equal(DatapadOutcome.InvalidId, result.Outcome);
    }

    [Fact]
    public async Task InvalidDetailsAreRefusedAndNothingIsSaved()
    {
        await Datapads.CreateDatapadAsync(Guid.NewGuid(), DatapadTestData.Definition() with { HackingDifficulty = -1 }, Token);

        Assert.Equal(0, (await Datapads.GetDatapadsAsync(new DatapadQuery(null, true, 1), Token)).TotalCount);
    }

    [Fact]
    public async Task DuplicateNameIsRefusedIgnoringCase()
    {
        await data.DatapadAsync("Captain's log", "ABC123");

        var result = await Datapads.CreateDatapadAsync(Guid.NewGuid(), DatapadTestData.Definition("CAPTAIN'S LOG", "XYZ789"), Token);

        Assert.Equal(DatapadOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task DuplicateAccessCodeIsRefusedIgnoringCase()
    {
        await data.DatapadAsync("Captain's log", "ABC123");

        var result = await Datapads.CreateDatapadAsync(Guid.NewGuid(), DatapadTestData.Definition("Engineer's log", "abc123"), Token);

        Assert.Equal(DatapadOutcome.AccessCodeAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task ConcurrentCreationsWithTheSameNameLeaveOneDatapad()
    {
        var results = await factory.Clock.RaceAsync(
            () => Datapads.CreateDatapadAsync(Guid.NewGuid(), DatapadTestData.Definition("Log", "AAA111"), Token),
            () => Datapads.CreateDatapadAsync(Guid.NewGuid(), DatapadTestData.Definition("Log", "BBB222"), Token));

        Assert.Equal([DatapadOutcome.Succeeded, DatapadOutcome.NameAlreadyUsed], results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task ConcurrentCreationsWithTheSameAccessCodeLeaveOneDatapad()
    {
        var results = await factory.Clock.RaceAsync(
            () => Datapads.CreateDatapadAsync(Guid.NewGuid(), DatapadTestData.Definition("First", "AAA111"), Token),
            () => Datapads.CreateDatapadAsync(Guid.NewGuid(), DatapadTestData.Definition("Second", "AAA111"), Token));

        Assert.Equal([DatapadOutcome.Succeeded, DatapadOutcome.AccessCodeAlreadyUsed],
            results.Select(result => result.Outcome).Order());
    }

    [Fact]
    public async Task EditChangesTheDetailsAndTheVersion()
    {
        var datapad = await data.DatapadAsync();

        var result = await Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version,
            new DatapadDefinition("Engineer's log", null, "xyz789", 5), Token);

        Assert.Equal(("Engineer's log", (string?)null, "XYZ789", 5, 2L),
            (result.Value!.Name, result.Value.Description, result.Value.AccessCode, result.Value.HackingDifficulty, result.Value.Version));
    }

    [Fact]
    public async Task EditCannotLeaveTheAccessCodeBlank()
    {
        var datapad = await data.DatapadAsync();

        var result = await Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version,
            DatapadTestData.Definition(accessCode: ""), Token);

        Assert.Equal(DatapadOutcome.InvalidAccessCode, result.Outcome);
    }

    [Fact]
    public async Task EditMayKeepItsOwnNameAndCode()
    {
        var datapad = await data.DatapadAsync();

        var result = await Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version,
            DatapadTestData.Definition() with { HackingDifficulty = 9 }, Token);

        Assert.Equal(DatapadOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task EditToAnotherDatapadsCodeIsRefused()
    {
        await data.DatapadAsync("First", "AAA111");
        var second = await data.DatapadAsync("Second", "BBB222");

        var result = await Datapads.UpdateDatapadAsync(second.DatapadId, second.Version,
            DatapadTestData.Definition("Second", "AAA111"), Token);

        Assert.Equal(DatapadOutcome.AccessCodeAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task StaleEditIsRefused()
    {
        var datapad = await data.DatapadAsync();
        await Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version, DatapadTestData.Definition("Second"), Token);

        var result = await Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version, DatapadTestData.Definition("Third"), Token);

        Assert.Equal(DatapadOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task TreeChangesDoNotMakeADetailsEditStale()
    {
        var datapad = await data.DatapadAsync();
        await data.FolderAsync(datapad);

        var result = await Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version, DatapadTestData.Definition("Second"), Token);

        Assert.Equal(DatapadOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task EditOfAnUnknownDatapadIsNotFound()
    {
        var result = await Datapads.UpdateDatapadAsync(Guid.NewGuid(), 1, DatapadTestData.Definition(), Token);

        Assert.Equal(DatapadOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ArchivedDatapadCanStillBeEdited()
    {
        var datapad = await data.ArchivedAsync(await data.DatapadAsync());

        var result = await Datapads.UpdateDatapadAsync(datapad.DatapadId, datapad.Version, DatapadTestData.Definition("Second"), Token);

        Assert.Equal((DatapadOutcome.Succeeded, true), (result.Outcome, result.Value?.IsArchived));
    }

    [Fact]
    public async Task ArchiveThenUnarchiveRestoresTheDatapad()
    {
        var datapad = await data.ArchivedAsync(await data.DatapadAsync());

        var result = await Datapads.UnarchiveDatapadAsync(datapad.DatapadId, Token);

        Assert.False(result.Value!.IsArchived);
    }

    [Fact]
    public async Task ArchivingTwiceSucceeds()
    {
        var datapad = await data.ArchivedAsync(await data.DatapadAsync());

        var result = await Datapads.ArchiveDatapadAsync(datapad.DatapadId, Token);

        Assert.Equal((DatapadOutcome.Succeeded, true), (result.Outcome, result.Value?.IsArchived));
    }

    [Fact]
    public async Task ArchivingAnUnknownDatapadIsNotFound()
    {
        Assert.Equal(DatapadOutcome.NotFound, (await Datapads.ArchiveDatapadAsync(Guid.NewGuid(), Token)).Outcome);
    }

    [Fact]
    public async Task ListLeavesOutArchivedDatapadsAndSortsByName()
    {
        await data.DatapadAsync("Zulu", "ZZZ111");
        await data.ArchivedAsync(await data.DatapadAsync("Mike", "MMM111"));
        await data.DatapadAsync("alpha", "AAA111");

        var page = await Datapads.GetDatapadsAsync(new DatapadQuery(null, false, 1), Token);

        Assert.Equal(["alpha", "Zulu"], page.Items.Select(datapad => datapad.Name));
    }

    [Fact]
    public async Task ListIncludesArchivedDatapadsWhenAsked()
    {
        await data.DatapadAsync("Zulu", "ZZZ111");
        await data.ArchivedAsync(await data.DatapadAsync("Mike", "MMM111"));

        var page = await Datapads.GetDatapadsAsync(new DatapadQuery(null, true, 1), Token);

        Assert.Equal(["Mike", "Zulu"], page.Items.Select(datapad => datapad.Name));
    }

    [Theory]
    [InlineData("battered")]
    [InlineData("REACTOR")]
    [InlineData("engine room")]
    public async Task SearchFindsTheNameDescriptionFolderNamesAndFileText(string search)
    {
        var datapad = await data.DatapadAsync("Captain's log", "ABC123");
        var (_, folderId) = await data.FolderAsync(datapad, "Engine room");
        await data.FileAsync(datapad, DatapadTestData.File(folderId, body: "The reactor is offline."));
        await Datapads.CreateDatapadAsync(Guid.NewGuid(), new DatapadDefinition("Other", "A clean datapad.", "XYZ789", 0), Token);

        var page = await Datapads.GetDatapadsAsync(new DatapadQuery(search, false, 1), Token);

        Assert.Equal(["Captain's log"], page.Items.Select(item => item.Name));
    }

    [Fact]
    public async Task SearchDoesNotFindTextOfARemovedFile()
    {
        var datapad = await data.DatapadAsync();
        var (withFile, fileId) = await data.FileAsync(datapad, DatapadTestData.File(body: "The reactor is offline."));
        await data.Tree.RemoveFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(withFile, fileId).Version, Token);

        var page = await Datapads.GetDatapadsAsync(new DatapadQuery("reactor", false, 1), Token);

        Assert.Equal(0, page.TotalCount);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task ListIsSplitIntoPagesOfFiftyAndALaterPageIsTheLastOne(int pageNumber)
    {
        for (var index = 0; index < DatapadQuery.PageSize + 1; index++)
        {
            await Datapads.CreateDatapadAsync(Guid.NewGuid(), new DatapadDefinition($"Pad {index:D2}", null, null, 0), Token);
        }

        var page = await Datapads.GetDatapadsAsync(new DatapadQuery(null, false, pageNumber), Token);

        Assert.Equal(("Pad 50", 2, 2, 51L),
            (string.Join(',', page.Items.Select(item => item.Name)), page.PageNumber, page.PageCount, page.TotalCount));
    }

    [Fact]
    public async Task UnknownDatapadIsNull()
    {
        Assert.Null(await Datapads.GetDatapadAsync(Guid.NewGuid(), Token));
    }
}
