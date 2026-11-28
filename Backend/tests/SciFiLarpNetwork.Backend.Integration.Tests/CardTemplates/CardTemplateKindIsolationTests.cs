using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

/// <summary>Each card kind keeps its own template, so changing one never changes another.</summary>
[Collection("Backend database integration")]
public sealed class CardTemplateKindIsolationTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly byte[] CharacterTemplate = Encoding.UTF8.GetBytes("#let data = json(\"cards.json\")\nCharacter template");
    private static readonly byte[] ItemTemplate = Encoding.UTF8.GetBytes("#let data = json(\"cards.json\")\nItem template");
    private static readonly CharacterCardDocument CharacterSample =
        new("en", new Dictionary<string, string>(), SampleCharacterCards.Cards);
    private static readonly ItemCardDocument ItemSample = new("en", new Dictionary<string, string>(), SampleItemCards.Cards);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ICharacterCardTemplateService CharacterTemplates => factory.Services.GetRequiredService<ICharacterCardTemplateService>();

    private IItemCardTemplateService ItemTemplates => factory.Services.GetRequiredService<IItemCardTemplateService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ItemUploadLeavesTheCharacterTemplateAsTheDefault()
    {
        await ItemTemplates.UploadAsync(0, ItemTemplate, ItemSample, Token);

        Assert.Equal(new CardTemplateSummary(true, null, null, 0), await CharacterTemplates.GetTemplateAsync(Token));
    }

    [Fact]
    public async Task CharacterUploadLeavesTheItemTemplateAsTheDefault()
    {
        await CharacterTemplates.UploadAsync(0, CharacterTemplate, CharacterSample, Token);

        Assert.Equal(new CardTemplateSummary(true, null, null, 0), await ItemTemplates.GetTemplateAsync(Token));
    }

    [Fact]
    public async Task EachKindKeepsItsOwnUpload()
    {
        await CharacterTemplates.UploadAsync(0, CharacterTemplate, CharacterSample, Token);
        await ItemTemplates.UploadAsync(0, ItemTemplate, ItemSample, Token);

        Assert.Equal(
            [CharacterTemplate, ItemTemplate],
            [await CharacterTemplates.GetSourceAsync(Token), await ItemTemplates.GetSourceAsync(Token)]);
    }

    [Fact]
    public async Task ItemResetKeepsTheUploadedCharacterTemplate()
    {
        await CharacterTemplates.UploadAsync(0, CharacterTemplate, CharacterSample, Token);
        await ItemTemplates.UploadAsync(0, ItemTemplate, ItemSample, Token);

        await ItemTemplates.ResetAsync(1, Token);

        Assert.Equal(CharacterTemplate, await CharacterTemplates.GetSourceAsync(Token));
    }

    [Fact]
    public async Task CharacterResetKeepsTheUploadedItemTemplate()
    {
        await CharacterTemplates.UploadAsync(0, CharacterTemplate, CharacterSample, Token);
        await ItemTemplates.UploadAsync(0, ItemTemplate, ItemSample, Token);

        await CharacterTemplates.ResetAsync(1, Token);

        Assert.Equal(ItemTemplate, await ItemTemplates.GetSourceAsync(Token));
    }
}
