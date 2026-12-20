using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Contacts.ContactsTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Contacts;

/// <summary>Contact requests sent again after a lost answer (client request ids, WEBFORM-34).</summary>
[Collection("Contacts database")]
public sealed class ContactRequestIdsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly Guid RequestId = new("0b1f3c52-2a0e-4b4e-8f39-6a0e5d1c7b90");

    private readonly ContactsTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RepeatedAddReturnsTheFirstResult()
    {
        var kira = await data.SignedInAsync();
        var first = await data.AddedAsync(kira, requestId: RequestId);

        Assert.Equal(first, await data.AddedAsync(kira, requestId: RequestId));
    }

    [Fact]
    public async Task RepeatedAddSavesOneContact()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, requestId: RequestId);
        await data.AddedAsync(kira, requestId: RequestId);

        Assert.Single(await data.ListAsync(kira));
    }

    [Fact]
    public async Task TwoOverlappingCopiesOfOneAddReturnTheSameResult()
    {
        var kira = await data.SignedInAsync();
        SavedContactSnapshot? copy = null;
        factory.NextCommit.ArmBeforeSaveOf<ContactAdded>(async () => copy = await data.AddedAsync(kira, requestId: RequestId));

        var first = await data.AddedAsync(kira, requestId: RequestId);

        Assert.Equal(copy, first);
    }

    [Fact]
    public async Task AddWhoseCopyIsSavedJustAfterTheIdLookupReturnsTheSameResult()
    {
        var kira = await data.SignedInAsync();
        SavedContactSnapshot? copy = null;
        ArmBeforeTheContactsAreRead(async () => copy = await data.AddedAsync(kira, requestId: RequestId));

        var first = await data.AddedAsync(kira, requestId: RequestId);

        Assert.Equal(copy, first);
    }

    [Fact]
    public async Task EditWhoseCopyIsSavedJustAfterTheIdLookupReturnsTheSameResult()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        ArmBeforeTheContactsAreRead(async () =>
        {
            using var copy = await data.EditAsync(kira, contact, "Vexis", requestId: RequestId);
        });

        using var response = await data.EditAsync(kira, contact, "Vexis", requestId: RequestId);

        Assert.Equal(contact with { Version = 2 }, await SavedAsync(response));
    }

    private void ArmBeforeTheContactsAreRead(Func<Task> act) =>
        factory.NextRead.ArmBeforeReadOf<ContactListDocument>(factory.Services.GetRequiredService<IDocumentStore>(), act);

    [Fact]
    public async Task RequestClosedWhileItIsBeingSavedIsRefused()
    {
        var kira = await data.SignedInAsync();
        factory.NextCommit.ArmBeforeSaveOf<ContactAdded>(async () =>
        {
            using var closed = await data.CloseAsync(kira, "add", RequestId);
        });

        using var response = await data.AddAsync(kira, requestId: RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RepeatedEditReturnsTheFirstResult()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        using var first = await data.EditAsync(kira, contact, "Vexis", requestId: RequestId);

        using var repeated = await data.EditAsync(kira, contact, "Vexis", requestId: RequestId);

        Assert.Equal(await SavedAsync(first), await SavedAsync(repeated));
    }

    [Fact]
    public async Task RepeatedRemovalReturnsTheFirstResult()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        using var first = await data.RemoveAsync(kira, contact, RequestId);

        using var repeated = await data.RemoveAsync(kira, contact, RequestId);

        Assert.Equal(await SavedAsync(first), await SavedAsync(repeated));
    }

    [Fact]
    public async Task SameIdWithDifferentContentIsRefused()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, requestId: RequestId);

        using var response = await data.AddAsync(kira, name: "Vexis", requestId: RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SameIdFromAnotherCharacterIsANewRequest()
    {
        var kira = await data.SignedInAsync();
        var first = await data.AddedAsync(kira, requestId: RequestId);
        var zed = await data.SignedInAsync("Zed", "zed");

        Assert.NotEqual(first.ContactId, (await data.AddedAsync(zed, requestId: RequestId)).ContactId);
    }

    [Fact]
    public async Task SameIdForAnotherActionIsANewRequest()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira, requestId: RequestId);

        using var response = await data.EditAsync(kira, contact, "Vexis", requestId: RequestId);

        Assert.Equal(contact with { Version = 2 }, await SavedAsync(response));
    }

    [Fact]
    public async Task ClosingACarriedOutRequestReturnsItsResult()
    {
        var kira = await data.SignedInAsync();
        var first = await data.AddedAsync(kira, requestId: RequestId);

        using var response = await data.CloseAsync(kira, "add", RequestId);

        Assert.Equal(first, await SavedAsync(response));
    }

    [Theory]
    [InlineData("add", 2)]
    [InlineData("remove", 0)]
    public async Task ClosedRequestOffersChangesOnlyWhileTheContactExists(string action, int actions)
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira, requestId: RequestId);
        using var removed = action == "remove" ? await data.RemoveAsync(kira, contact, RequestId) : null;

        using var response = await data.CloseAsync(kira, action, RequestId);

        Assert.Equal(actions, (await ReadAsync(response)).ActionNames().Length);
    }

    [Fact]
    public async Task ClosingARequestThatNeverArrivedSaysSo()
    {
        var kira = await data.SignedInAsync();

        using var response = await data.CloseAsync(kira, "add", RequestId);

        Assert.False((await ReadAsync(response)).Property("succeeded").GetBoolean());
    }

    [Fact]
    public async Task ClosedRequestThatArrivesLateIsRefused()
    {
        var kira = await data.SignedInAsync();
        using var closed = await data.CloseAsync(kira, "add", RequestId);

        using var response = await data.AddAsync(kira, requestId: RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ClosingDoesNotTellAboutAnotherCharactersRequest()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, requestId: RequestId);
        var zed = await data.SignedInAsync("Zed", "zed");

        using var response = await data.CloseAsync(zed, "add", RequestId);

        Assert.False((await ReadAsync(response)).Property("succeeded").GetBoolean());
    }

    [Fact]
    public async Task EmptyIdIsRefused()
    {
        var kira = await data.SignedInAsync();

        using var response = await data.AddAsync(kira, requestId: Guid.Empty);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task FailedSaveAnswersAnError()
    {
        var kira = await data.SignedInAsync();
        factory.NextCommit.FailNextSaveOf<ContactAdded>(new NpgsqlException("The test made the database fail."));

        using var response = await data.AddAsync(kira, requestId: RequestId);

        Assert.True((int)response.StatusCode >= 500);
    }

    [Fact]
    public async Task RequestWhoseSaveFailedWorksWhenSentAgain()
    {
        var kira = await data.SignedInAsync();
        factory.NextCommit.FailNextSaveOf<ContactAdded>(new NpgsqlException("The test made the database fail."));
        using var failed = await data.AddAsync(kira, requestId: RequestId);
        await data.AddedAsync(kira, requestId: RequestId);

        Assert.Single(await data.ListAsync(kira));
    }
}
