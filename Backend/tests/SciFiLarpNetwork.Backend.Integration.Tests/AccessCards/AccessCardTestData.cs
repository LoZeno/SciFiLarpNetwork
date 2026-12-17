using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.LarpEvents;
using UglyToad.PdfPig;

namespace SciFiLarpNetwork.Backend.Tests.Integration.AccessCards;

/// <summary>Creates events with registered characters and prints their access cards through the public services.</summary>
internal sealed partial class AccessCardTestData(AdministratorAuthenticationFactory factory)
{
    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>
    {
        ["documentTitle"] = "Network access cards",
        ["card"] = "Network access card",
        ["validity"] = "Valid",
        ["accessCode"] = "Access code"
    };

    private readonly LarpEventTestData events = new(factory);

    public IAccessCardPrintService Prints => factory.Services.GetRequiredService<IAccessCardPrintService>();

    public IAccessCodeService Codes => factory.Services.GetRequiredService<IAccessCodeService>();

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public static DateOnly Day(int index) => LarpEventTestData.FirstDay.AddDays(index);

    /// <summary>An event with <paramref name="dayCount"/> days from <see cref="LarpEventTestData.FirstDay"/>.</summary>
    public Task<LarpEventSummary> EventAsync(string name = "Fort weekend", int dayCount = 3) =>
        events.CreateEventAsync(name, dayCount);

    /// <summary>A character registered for the event's days at <paramref name="dayIndexes"/>, or every day.</summary>
    public async Task<CharacterSummary> RegisteredAsync(LarpEventSummary larpEvent, string name = "Kira",
        params int[] dayIndexes)
    {
        var character = await events.CreateCharacterAsync(name);
        await RegisterAsync(larpEvent, character, dayIndexes);
        return character;
    }

    public async Task RegisterAsync(LarpEventSummary larpEvent, CharacterSummary character, params int[] dayIndexes)
    {
        Guid[] dayIds = dayIndexes.Length == 0
            ? LarpEventTestData.AllDays(larpEvent)
            : [.. dayIndexes.Select(index => larpEvent.Days[index].DayId)];
        await events.Participants.RegisterAsync(larpEvent.EventId, character.CharacterId, dayIds, Token);
    }

    public Task<CharacterSummary> UnregisteredAsync(string name = "Vos") => events.CreateCharacterAsync(name);

    public Task<AccessCardPrintResult> PrintAsync(Guid eventId, params Guid[] characterIds) =>
        Prints.PrintAsync(Request(eventId, characterIds), Token);

    public Task<AccessCardPrintResult> PreviewAsync(Guid eventId, params Guid[] characterIds) =>
        Prints.PreviewAsync(Request(eventId, characterIds), Token);

    /// <summary>
    /// Prints one character's card without rendering it and returns the code it printed. The print is checked, because
    /// the card is drawn before it is saved: a print that was not saved still records a code that was never issued.
    /// </summary>
    public async Task<string> PrintCodeAsync(LarpEventSummary larpEvent, CharacterSummary character)
    {
        AccessCardPrintResult? result = null;
        var cards = await factory.AccessCardRenderer.CardsWithoutRenderingAsync(async () =>
            result = await PrintAsync(larpEvent.EventId, character.CharacterId));
        return result?.Outcome == AccessCardOutcome.Succeeded
            ? cards.Single().AccessCode
            : throw new InvalidOperationException($"The setup print ended with {result?.Outcome}, so its code was not issued.");
    }

    public Task<AccessCodeHolder?> FindAsync(string code, DateOnly gameDay) => Codes.FindAsync(code, gameDay, Token);

    /// <summary>Every word of the PDF that looks like a printed access code, in print order.</summary>
    public static string[] CodesIn(byte[] pdf) => [.. Words(pdf).Where(word => PrintedCode().IsMatch(word))];

    /// <summary>How many access codes the first page shows on card fronts (left half) and on card backs (right half).</summary>
    public static (int Front, int Back) CodesPerSide(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var page = document.GetPage(1);
        var codes = page.GetWords().Where(word => PrintedCode().IsMatch(word.Text)).ToArray();
        var onFront = codes.Count(word => word.BoundingBox.Left < page.Width / 2);
        return (onFront, codes.Length - onFront);
    }

    public static string[] Words(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return [.. document.GetPages().SelectMany(page => page.GetWords()).Select(word => word.Text)];
    }

    public static int PageCount(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.NumberOfPages;
    }

    private static AccessCardPrintRequest Request(Guid eventId, Guid[] characterIds) => new(eventId, characterIds, "en", Labels);

    [GeneratedRegex("^[0-9A-Z]{4}-[0-9A-Z]{4}-[0-9A-Z]{4}$")]
    private static partial Regex PrintedCode();
}
