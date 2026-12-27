using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Domain.Events.AccessCodeEvents;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;
using SciFiLarpNetwork.Backend.Tests.Integration.LarpEvents;

namespace SciFiLarpNetwork.Backend.Tests.Integration.AccessCards;

[Collection("AccessCards database")]
public sealed class AccessCardPrintServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    private readonly AccessCardTestData data = new(factory);

    private static CancellationToken Token => AccessCardTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodesUseOnlyTheAlphabetWithoutLookAlikes()
    {
        var larpEvent = await data.EventAsync();
        List<Guid> characterIds = [];
        for (var index = 0; index < 20; index++)
        {
            characterIds.Add((await data.RegisteredAsync(larpEvent, $"Pilot {index}")).CharacterId);
        }

        var result = await data.PrintAsync(larpEvent.EventId, [.. characterIds]);

        Assert.All(AccessCardTestData.CodesIn(result.Pdf!),
            code => Assert.All(code.Replace("-", string.Empty, StringComparison.Ordinal), character => Assert.Contains(character, Alphabet)));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task EveryPrintedCardHasAnAccessCodeInThreeGroupsOfFour()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent, "Kira");
        var vos = await data.RegisteredAsync(larpEvent, "Vos");

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId, vos.CharacterId);

        Assert.Equal(2, AccessCardTestData.CodesIn(result.Pdf!).Length);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task EachCharacterGetsItsOwnCode()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent, "Kira");
        var vos = await data.RegisteredAsync(larpEvent, "Vos");
        var tam = await data.RegisteredAsync(larpEvent, "Tam");

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId, vos.CharacterId, tam.CharacterId);

        Assert.Equal(3, AccessCardTestData.CodesIn(result.Pdf!).Distinct().Count());
    }

    [Fact]
    public async Task PrintedCodeFindsItsHolderOnAGameDay()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var code = await data.PrintCodeAsync(larpEvent, kira);

        var holder = await data.FindAsync(code, AccessCardTestData.Day(1));

        Assert.Equal(new AccessCodeHolder(kira.CharacterId, larpEvent.EventId, holder!.Card), holder);
    }

    [Theory]
    [InlineData("lower case")]
    [InlineData("without hyphens")]
    [InlineData("with spaces")]
    public async Task CodeIsFoundHoweverItIsTyped(string typing)
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var code = await data.PrintCodeAsync(larpEvent, kira);
        var typed = typing switch
        {
            "lower case" => code.ToLowerInvariant(),
            "without hyphens" => code.Replace("-", string.Empty, StringComparison.Ordinal),
            _ => code.Replace("-", " ", StringComparison.Ordinal)
        };

        var holder = await data.FindAsync(typed, AccessCardTestData.Day(0));

        Assert.Equal(kira.CharacterId, holder?.CharacterId);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public async Task CodeIsNotFoundOnADayOutsideItsEvent(int dayIndex)
    {
        var larpEvent = await data.EventAsync(dayCount: 3);
        var kira = await data.RegisteredAsync(larpEvent);
        var code = await data.PrintCodeAsync(larpEvent, kira);

        var holder = await data.FindAsync(code, AccessCardTestData.Day(dayIndex));

        Assert.Null(holder);
    }

    [Fact]
    public async Task CodeIsFoundOnAnEventDayTheCharacterIsNotRegisteredFor()
    {
        var larpEvent = await data.EventAsync(dayCount: 3);
        var kira = await data.RegisteredAsync(larpEvent, "Kira", 0);
        var code = await data.PrintCodeAsync(larpEvent, kira);

        var holder = await data.FindAsync(code, AccessCardTestData.Day(2));

        Assert.Equal(kira.CharacterId, holder?.CharacterId);
    }

    [Fact]
    public async Task ReprintVoidsThePreviousCode()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var first = await data.PrintCodeAsync(larpEvent, kira);
        await data.PrintCodeAsync(larpEvent, kira);

        var holder = await data.FindAsync(first, AccessCardTestData.Day(0));

        Assert.Null(holder);
    }

    [Fact]
    public async Task ReprintedCodeFindsItsHolder()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        await data.PrintCodeAsync(larpEvent, kira);
        var second = await data.PrintCodeAsync(larpEvent, kira);

        var holder = await data.FindAsync(second, AccessCardTestData.Day(0));

        Assert.Equal(kira.CharacterId, holder?.CharacterId);
    }

    [Fact]
    public async Task ReprintKeepsTheOtherCharactersCodes()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent, "Kira");
        var vos = await data.RegisteredAsync(larpEvent, "Vos");
        var vosCode = await data.PrintCodeAsync(larpEvent, vos);
        await data.PrintCodeAsync(larpEvent, kira);

        var holder = await data.FindAsync(vosCode, AccessCardTestData.Day(0));

        Assert.Equal(vos.CharacterId, holder?.CharacterId);
    }

    [Fact]
    public async Task PrintingAtAnotherEventKeepsTheFirstEventsCode()
    {
        var first = await data.EventAsync("Fort weekend");
        var kira = await data.RegisteredAsync(first);
        var firstCode = await data.PrintCodeAsync(first, kira);
        var second = await data.EventAsync("Supply run");
        await data.RegisterAsync(second, kira);
        await data.PrintCodeAsync(second, kira);

        var holder = await data.FindAsync(firstCode, AccessCardTestData.Day(0));

        Assert.Equal(new AccessCodeHolder(kira.CharacterId, first.EventId, holder!.Card), holder);
    }

    [Fact]
    public async Task SampleCodeFindsNoHolder()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        await data.PrintCodeAsync(larpEvent, kira);

        var holder = await data.FindAsync(IAccessCardPrintService.SampleCode, AccessCardTestData.Day(0));

        Assert.Null(holder);
    }

    [Theory]
    [InlineData("")]
    [InlineData("K7QM-3XRP-W9T")]
    [InlineData("K7QM-3XRP-W9TDA")]
    [InlineData("K7QM-3XRP-W9T0")]
    [InlineData("K7QM-3XRP-W9TO")]
    [InlineData("K7QM-3XRP-W9T1")]
    [InlineData("K7QM-3XRP-W9TI")]
    public async Task MalformedCodeFindsNoHolder(string code)
    {
        var holder = await data.FindAsync(code, AccessCardTestData.Day(0));

        Assert.Null(holder);
    }

    [Fact]
    public async Task OnlyTheSha256HashOfTheCodeIsStored()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var code = await data.PrintCodeAsync(larpEvent, kira);

        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var stored = await query.Query<AccessCodeSecretDocument>().Select(secret => secret.CodeHash).ToListAsync(Token);

        Assert.Equal([Sha256(code.Replace("-", string.Empty, StringComparison.Ordinal))], stored);
    }

    [Fact]
    public async Task EachPrintIsRecordedAsAnEventOfTheCharacterAtTheEvent()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        await data.PrintCodeAsync(larpEvent, kira);
        await data.PrintCodeAsync(larpEvent, kira);

        var issued = await IssuedEventsAsync();

        Assert.Equal([(larpEvent.EventId, kira.CharacterId), (larpEvent.EventId, kira.CharacterId)],
            issued.Select(e => (e.EventId, e.CharacterId)));
    }

    [Fact]
    public async Task NoEventHoldsTheCodeOrItsHash()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var code = await data.PrintCodeAsync(larpEvent, kira);
        var normalized = code.Replace("-", string.Empty, StringComparison.Ordinal);

        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var payloads = (await query.Events.QueryAllRawEvents().ToListAsync(Token))
            .Select(e => JsonSerializer.Serialize(e.Data, e.EventType))
            .ToArray();

        Assert.DoesNotContain(payloads, payload =>
            payload.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
            payload.Contains(code, StringComparison.OrdinalIgnoreCase) ||
            payload.Contains(Sha256(normalized), StringComparison.OrdinalIgnoreCase));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PreviewPrintsTheSampleCode()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);

        var result = await data.PreviewAsync(larpEvent.EventId, kira.CharacterId);

        Assert.Equal([IAccessCardPrintService.SampleCode], AccessCardTestData.CodesIn(result.Pdf!));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PreviewKeepsThePrintedCode()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var code = await data.PrintCodeAsync(larpEvent, kira);
        await data.PreviewAsync(larpEvent.EventId, kira.CharacterId);

        var holder = await data.FindAsync(code, AccessCardTestData.Day(0));

        Assert.Equal(kira.CharacterId, holder?.CharacterId);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PreviewRecordsNoEvent()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);

        await data.PreviewAsync(larpEvent.EventId, kira.CharacterId);

        Assert.Empty(await IssuedEventsAsync());
    }

    [Fact]
    public async Task EmptySelectionIsRefused()
    {
        var larpEvent = await data.EventAsync();

        var result = await data.PrintAsync(larpEvent.EventId);

        Assert.Equal(AccessCardOutcome.NoCharactersSelected, result.Outcome);
    }

    [Fact]
    public async Task MoreCardsThanOnePrintHoldsAreRefused()
    {
        var larpEvent = await data.EventAsync();

        var result = await data.PrintAsync(larpEvent.EventId,
            [.. Enumerable.Range(0, IAccessCardPrintService.MaxCards + 1).Select(_ => Guid.NewGuid())]);

        Assert.Equal(AccessCardOutcome.TooManyCharacters, result.Outcome);
    }

    [Fact]
    public async Task UnknownCharactersAreReported()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var unknown = Guid.NewGuid();

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId, unknown);

        Assert.Equivalent(new { Outcome = AccessCardOutcome.UnknownCharacters, Ids = new[] { unknown } },
            new { result.Outcome, Ids = result.UnknownCharacterIds.ToArray() });
    }

    [Fact]
    public async Task CharacterNotRegisteredForTheEventIsRefused()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var vos = await data.UnregisteredAsync();

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId, vos.CharacterId);

        Assert.Equal(AccessCardOutcome.NotRegistered, result.Outcome);
    }

    [Fact]
    public async Task RefusedPrintRecordsNoEvent()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var vos = await data.UnregisteredAsync();

        await data.PrintAsync(larpEvent.EventId, kira.CharacterId, vos.CharacterId);

        Assert.Empty(await IssuedEventsAsync());
    }

    [Fact]
    public async Task UnknownEventIsRefused()
    {
        var result = await data.PrintAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(AccessCardOutcome.EventNotFound, result.Outcome);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task RepeatedCharacterIsPrintedOnce()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId, kira.CharacterId);

        Assert.Single(AccessCardTestData.CodesIn(result.Pdf!));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ClosedEventCanBePrinted()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        await new LarpEventTestData(factory).CloseAsync(larpEvent);

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId);

        Assert.Equal(AccessCardOutcome.Succeeded, result.Outcome);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task FailedRenderKeepsThePreviousCode()
    {
        var larpEvent = await data.EventAsync();
        var boom = await data.RegisteredAsync(larpEvent, "Boom");
        var code = await data.PrintCodeAsync(larpEvent, boom);
        await UploadTemplateFailingOnAsync("Boom");

        await Record.ExceptionAsync(() => data.PrintAsync(larpEvent.EventId, boom.CharacterId));

        Assert.Equal(boom.CharacterId, (await data.FindAsync(code, AccessCardTestData.Day(0)))?.CharacterId);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task FailedRenderIsReportedAsARenderingFailure()
    {
        var larpEvent = await data.EventAsync();
        var boom = await data.RegisteredAsync(larpEvent, "Boom");
        await UploadTemplateFailingOnAsync("Boom");

        var failure = await Record.ExceptionAsync(() => data.PrintAsync(larpEvent.EventId, boom.CharacterId));

        Assert.IsAssignableFrom<CardRenderingException>(failure);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task DatabaseFailureIsReportedAsNotSaved()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        factory.NextCommit.FailNextSaveOf<AccessCodeIssued>(DatabaseFailures.Refusal());

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId);

        Assert.Equal(AccessCardOutcome.NotSaved, result.Outcome);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ConnectionLostDuringTheSaveIsNotReportedAsNotSaved()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        factory.NextCommit.FailNextSaveOf<AccessCodeIssued>(DatabaseFailures.LostConnection());

        await Assert.ThrowsAsync<NpgsqlException>(() => data.PrintAsync(larpEvent.EventId, kira.CharacterId));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task DatabaseShutdownDuringTheSaveIsNotReportedAsNotSaved()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        factory.NextCommit.FailNextSaveOf<AccessCodeIssued>(DatabaseFailures.Answer(PostgresErrorCodes.AdminShutdown));

        await Assert.ThrowsAsync<PostgresException>(() => data.PrintAsync(larpEvent.EventId, kira.CharacterId));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task DatabaseFailureIsLoggedWithTheEventAndTheFailure()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        factory.NextCommit.FailNextSaveOf<AccessCodeIssued>(DatabaseFailures.Refusal());

        await data.PrintAsync(larpEvent.EventId, kira.CharacterId);

        Assert.Contains(factory.LogMessages.Messages, message =>
            message.Contains(larpEvent.EventId.ToString()) && message.Contains(nameof(PostgresException)));
    }

    [Fact]
    public async Task FailedSaveKeepsThePreviousCode()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        var code = await data.PrintCodeAsync(larpEvent, kira);
        factory.NextCommit.FailNextSaveOf<AccessCodeIssued>();

        await Record.ExceptionAsync(() => data.PrintAsync(larpEvent.EventId, kira.CharacterId));

        Assert.Equal(kira.CharacterId, (await data.FindAsync(code, AccessCardTestData.Day(0)))?.CharacterId);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintThatLosesARaceForTheSameCharacterIsRefused()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        factory.NextCommit.ArmBeforeSaveOf<AccessCodeIssued>(() => data.PrintAsync(larpEvent.EventId, kira.CharacterId));

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId);

        Assert.Equal(AccessCardOutcome.ConcurrentChange, result.Outcome);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task RaceAgainstAnEarlierPrintIsRefused()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        await data.PrintCodeAsync(larpEvent, kira);
        factory.NextCommit.ArmBeforeSaveOf<AccessCodeIssued>(() => data.PrintAsync(larpEvent.EventId, kira.CharacterId));

        var result = await data.PrintAsync(larpEvent.EventId, kira.CharacterId);

        Assert.Equal(AccessCardOutcome.ConcurrentChange, result.Outcome);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task RaceWinnersCodeKeepsWorking()
    {
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        string? winner = null;
        factory.NextCommit.ArmBeforeSaveOf<AccessCodeIssued>(async () => winner = await data.PrintCodeAsync(larpEvent, kira));
        await data.PrintAsync(larpEvent.EventId, kira.CharacterId);

        var holder = await data.FindAsync(winner!, AccessCardTestData.Day(0));

        Assert.Equal(kira.CharacterId, holder?.CharacterId);
    }

    private async Task UploadTemplateFailingOnAsync(string characterName)
    {
        var templates = factory.Services.GetRequiredKeyedService<ICardTemplateService<AccessCardDocument>>(CardTemplateKeys.Access);
        var source = Encoding.UTF8.GetBytes(
            "#let data = json(\"cards.json\")\n" +
            $"#for card in data.cards {{ if card.characterName == \"{characterName}\" {{ panic(\"refused\") }} }}\nCards");
        var result = await templates.UploadAsync(0, source,
            new AccessCardDocument("en", AccessCardTestData.Labels, SampleAccessCards.Cards), Token);
        Assert.Equal(CardTemplateOutcome.Succeeded, result.Outcome);
    }

    private async Task<IReadOnlyList<AccessCodeIssued>> IssuedEventsAsync()
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await query.Events.QueryRawEventDataOnly<AccessCodeIssued>().ToListAsync(Token);
    }

    private static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
