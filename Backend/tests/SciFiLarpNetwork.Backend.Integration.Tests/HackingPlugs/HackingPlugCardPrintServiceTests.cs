using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;
using static SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs.HackingPlugTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

[Collection("HackingPlugs database")]
public sealed class HackingPlugCardPrintServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly HackingPlugTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PrintedCodeHasFourGroups() =>
        Assert.Matches("^[A-Z0-9]{4}(-[A-Z0-9]{4}){3}$", (await _data.CreateAsync()).Code);

    [Fact]
    public async Task CardShowsThePlugAsItIsNow()
    {
        var plug = await _data.CreateAsync();
        await _data.UseAsync(plug.Code);

        var cards = await factory.PlugCardRenderer.CardsWithoutRenderingAsync(() => _data.PrintAsync(plug.Plug.PlugId));

        Assert.Equal(new PlugCard("Spike", PlugPower.Guarantee(5), PlugUsageMode.Limited, 2, cards[0].Code), cards.Single());
    }

    [Fact]
    public async Task PrintedCodeWorks() => Assert.Null((await _data.UseAsync((await _data.CreateAsync()).Code)).Refusal);

    [Fact]
    public async Task PrintingAgainStopsTheOldCard()
    {
        var plug = await _data.CreateAsync();

        await _data.PrintCodeAsync(plug.Plug.PlugId);

        Assert.Equal(PlugUseRefusal.UnknownPlug, (await _data.UseAsync(plug.Code)).Refusal);
    }

    [Fact]
    public async Task PrintingAgainKeepsTheCardsOfOtherPlugs()
    {
        var spike = await _data.CreateAsync();
        var needle = await _data.CreateAsync(Spike with { Name = "Needle" });

        await _data.PrintCodeAsync(spike.Plug.PlugId);

        Assert.Null((await _data.UseAsync(needle.Code)).Refusal);
    }

    [Fact]
    public async Task EachPlugOfAPrintGetsItsOwnCode()
    {
        var spike = await _data.CreateWithoutCardAsync();
        var needle = await _data.CreateWithoutCardAsync(Spike with { Name = "Needle" });

        var cards = await factory.PlugCardRenderer.CardsWithoutRenderingAsync(() =>
            _data.PrintAsync(needle.PlugId, spike.PlugId, needle.PlugId));

        Assert.Equal((2, "Needle,Spike"), (cards.DistinctBy(card => card.Code).Count(), string.Join(',', cards.Select(card => card.Name))));
    }

    [Fact]
    public async Task OnlyTheHashOfTheCodeIsStored()
    {
        var plug = await _data.CreateAsync();

        await using var session = _data.OpenSession();
        var secret = await session.LoadAsync<HackingPlugSecretDocument>(plug.Plug.PlugId, Token);

        Assert.Contains(Hash(plug.Code), JsonSerializer.Serialize(secret), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PrintIsInTheAuditTrailWithoutTheCode()
    {
        var plug = await _data.CreateAsync();

        var printed = (await factory.LoadStreamEventsAsync(plug.Plug.PlugId)).Select(e => e.Data).OfType<HackingPlugCodeRegenerated>()
            .Single();

        var json = JsonSerializer.Serialize(printed);
        Assert.DoesNotContain(new[] { plug.Code, plug.Code.Replace("-", string.Empty), Hash(plug.Code) },
            secret => json.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task PrintThatLosesToAUseIsRefused()
    {
        var plug = await _data.CreateAsync();
        factory.NextCommit.ArmBeforeSaveOf<HackingPlugCodeRegenerated>(async () => await _data.UseAsync(plug.Code));
        PlugCardPrintResult? result = null;

        await factory.PlugCardRenderer.CardsWithoutRenderingAsync(async () => result = await _data.PrintAsync(plug.Plug.PlugId));

        Assert.Equal(PlugCardOutcome.ConcurrentChange, result?.Outcome);
    }

    [Fact]
    public async Task RefusedPrintKeepsTheOldCard()
    {
        var plug = await _data.CreateAsync();
        factory.NextCommit.ArmBeforeSaveOf<HackingPlugCodeRegenerated>(async () => await _data.UseAsync(plug.Code));

        await _data.PrintCodeAsync(plug.Plug.PlugId);

        Assert.Null((await _data.UseAsync(plug.Code)).Refusal);
    }

    [Fact]
    public async Task DatabaseFailureIsReportedAsNotSaved()
    {
        var plug = await _data.CreateAsync();

        var result = await PrintWithADatabaseFailureAsync(plug);

        Assert.Equal(PlugCardOutcome.NotSaved, result?.Outcome);
    }

    [Fact]
    public async Task ConnectionLostDuringTheSaveIsNotReportedAsNotSaved()
    {
        var plug = await _data.CreateAsync();

        await Assert.ThrowsAsync<NpgsqlException>(() =>
            PrintWithADatabaseFailureAsync(plug, DatabaseFailures.LostConnection()));
    }

    [Theory]
    [InlineData(PostgresErrorCodes.AdminShutdown)]
    [InlineData(PostgresErrorCodes.CrashShutdown)]
    [InlineData(PostgresErrorCodes.QueryCanceled)]
    [InlineData(PostgresErrorCodes.StatementCompletionUnknown)]
    [InlineData(PostgresErrorCodes.ConnectionFailure)]
    [InlineData("57P05")]
    public async Task ConnectionEndedByTheDatabaseDuringTheSaveIsNotReportedAsNotSaved(string sqlState)
    {
        var plug = await _data.CreateAsync();

        await Assert.ThrowsAsync<PostgresException>(() =>
            PrintWithADatabaseFailureAsync(plug, DatabaseFailures.Answer(sqlState)));
    }

    [Fact]
    public async Task DatabaseFailureKeepsTheOldCard()
    {
        var plug = await _data.CreateAsync();

        await PrintWithADatabaseFailureAsync(plug);

        Assert.Null((await _data.UseAsync(plug.Code)).Refusal);
    }

    [Fact]
    public async Task DatabaseFailureIsLogged()
    {
        await PrintWithADatabaseFailureAsync(await _data.CreateAsync());

        Assert.Contains(factory.LogMessages.Messages, message =>
            message.Contains("plug cards") && message.Contains(nameof(PostgresException)));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task FailedRenderKeepsTheOldCard()
    {
        var plug = await _data.CreateAsync();
        await UploadTemplateFailingOnAsync("Spike");

        var failure = await Record.ExceptionAsync(() => _data.PrintAsync(plug.Plug.PlugId));

        Assert.Equal((true, null), (failure is CardRenderingException, (await _data.UseAsync(plug.Code)).Refusal));
    }

    [Fact]
    public async Task PreviewShowsTheSampleCode()
    {
        var plug = await _data.CreateWithoutCardAsync();

        var cards = await factory.PlugCardRenderer.CardsWithoutRenderingAsync(() =>
            _data.Cards.PreviewAsync([plug.PlugId], CardTexts, Token));

        Assert.Equal(IPlugCardPrintService.SampleCode, cards.Single().Code);
    }

    [Fact]
    public async Task PreviewChangesNothing()
    {
        var plug = await _data.CreateAsync();

        await factory.PlugCardRenderer.CardsWithoutRenderingAsync(() =>
            _data.Cards.PreviewAsync([plug.Plug.PlugId], CardTexts, Token));

        Assert.Equal((plug.Plug, null),
            (await _data.Plugs.GetPlugAsync(plug.Plug.PlugId, Token), (await _data.UseAsync(plug.Code)).Refusal));
    }

    [Fact]
    public async Task SampleCodeOpensNothing()
    {
        await _data.CreateAsync();

        Assert.Equal(PlugUseRefusal.UnknownPlug, (await _data.UseAsync(IPlugCardPrintService.SampleCode)).Refusal);
    }

    [Theory]
    [InlineData(0, PlugCardOutcome.NoPlugsSelected)]
    [InlineData(1, PlugCardOutcome.UnknownPlugs)]
    [InlineData(IPlugCardPrintService.MaxCards + 1, PlugCardOutcome.TooManyPlugs)]
    public async Task SelectionThatCannotBePrintedIsRefused(int count, PlugCardOutcome outcome)
    {
        Guid[] plugIds = [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];

        var results = (await _data.PrintAsync(plugIds), await _data.Cards.PreviewAsync(plugIds, CardTexts, Token));

        Assert.Equal((outcome, outcome), (results.Item1.Outcome, results.Item2.Outcome));
    }

    [Fact]
    public async Task UnknownPlugStopsTheWholePrint()
    {
        var plug = await _data.CreateAsync();

        await _data.PrintAsync(plug.Plug.PlugId, Guid.NewGuid());

        Assert.Null((await _data.UseAsync(plug.Code)).Refusal);
    }

    private static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Replace("-", string.Empty))));

    private async Task<PlugCardPrintResult?> PrintWithADatabaseFailureAsync(PrintedPlug plug, Exception? failure = null)
    {
        factory.NextCommit.FailNextSaveOf<HackingPlugCodeRegenerated>(failure ?? DatabaseFailures.Refusal());
        PlugCardPrintResult? result = null;
        await factory.PlugCardRenderer.CardsWithoutRenderingAsync(async () => result = await _data.PrintAsync(plug.Plug.PlugId));
        return result;
    }

    private async Task UploadTemplateFailingOnAsync(string plugName)
    {
        var templates = factory.Services.GetRequiredKeyedService<ICardTemplateService<PlugCardDocument>>(CardTemplateKeys.Plug);
        var source = Encoding.UTF8.GetBytes(
            "#let data = json(\"cards.json\")\n" +
            $"#for card in data.cards {{ if card.name == \"{plugName}\" {{ panic(\"refused\") }} }}\nCards");
        var result = await templates.UploadAsync(0, source, new PlugCardDocument(CardTexts, SamplePlugCards.Cards), Token);
        Assert.Equal(CardTemplateOutcome.Succeeded, result.Outcome);
    }
}
