using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Tests.Integration.AccessCards;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>A character with a printed access code for a three-day event, and the networks it may sign in to.</summary>
internal sealed class NetworkSignInTestData(AdministratorAuthenticationFactory factory)
{
    public AccessCardTestData Cards { get; } = new(factory);

    public INetworkSignInService SignIn => factory.Services.GetRequiredService<INetworkSignInService>();

    public ICharacterSessionService Sessions => factory.Services.GetRequiredService<ICharacterSessionService>();

    public IGameDayClock GameDayClock => factory.Services.GetRequiredService<IGameDayClock>();

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    private ICharacterService Characters => factory.Services.GetRequiredService<ICharacterService>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Local time on the event day at <paramref name="dayIndex"/>.</summary>
    public static DateTime On(int dayIndex, int hour, int minute = 0) =>
        AccessCardTestData.Day(dayIndex).ToDateTime(new TimeOnly(hour, minute));

    public void SetLocalNow(DateTime localNow) => factory.Clock.SetLocalNow(localNow);

    public async Task<Guid> DefaultNetworkAsync(string code = "public")
    {
        var networkId = await NetworkAsync(code);
        await Networks.MakeDefaultNetworkAsync(networkId, Token);
        return networkId;
    }

    public async Task<Guid> NetworkAsync(string code) =>
        (await Networks.CreateNetworkAsync(code, new NetworkDefinition($"Network {code}", null, NetworkTheme.Blue), Token))
        .Value!.NetworkId;

    /// <summary>
    /// A character registered for the event's days at <paramref name="dayIndexes"/>, or every day, with its printed
    /// code; the clock stands at noon of the first day.
    /// </summary>
    public async Task<SignedUpCharacter> SignedUpAsync(string name = "Kira", params int[] dayIndexes)
    {
        var larpEvent = await Cards.EventAsync();
        var character = await Cards.RegisteredAsync(larpEvent, name, dayIndexes);
        var code = await Cards.PrintCodeAsync(larpEvent, character);
        SetLocalNow(On(0, 12));
        return new SignedUpCharacter(larpEvent, character, code);
    }

    public async Task<CharacterSummary> ChangeAsync(
        CharacterSummary character,
        Func<CharacterDefinition, CharacterDefinition> change)
    {
        var current = (await Characters.GetCharacterAsync(character.CharacterId, Token))!;
        return (await Characters.UpdateCharacterAsync(
            current.CharacterId, current.Version, change(CharacterDefinitions.From(current)), Token)).Value!;
    }

    public Task UnregisterAsync(SignedUpCharacter signedUp, int dayIndex) =>
        factory.Services.GetRequiredService<ILarpEventParticipantService>().UnregisterAsync(signedUp.Event.EventId,
            signedUp.Character.CharacterId, [signedUp.Event.Days[dayIndex].DayId], Token);

    /// <summary>Registers the character for another event, without printing its card; the clock stands at that event's
    /// day.</summary>
    public async Task<LarpEventSummary> OpenLaterEventAsync(CharacterSummary character)
    {
        const int laterDay = 20;
        var larpEvent = await Cards.EventAsync("Later weekend", dayCount: 0);
        larpEvent = (await factory.Services.GetRequiredService<ILarpEventDayService>()
            .AddDayAsync(larpEvent.EventId, AccessCardTestData.Day(laterDay), null, Token)).Value!;
        await Cards.RegisterAsync(larpEvent, character);
        SetLocalNow(On(laterDay, 12));
        return larpEvent;
    }

    public Task<SignInCredentialsResult> CreateCredentialsAsync(
        Guid deviceId, Guid networkId, string code, string userName, string password) =>
        factory.Services.GetRequiredService<ISignInCredentialsService>()
            .CreateAsync(deviceId, networkId, new NewSignInCredentials(code, userName, password), Token);

    public Task<NetworkSignInResult> SignInAsync(Guid deviceId, Guid networkId, string code) =>
        SignIn.SignInWithAccessCodeAsync(deviceId, networkId, code, Token);
}

internal sealed record SignedUpCharacter(LarpEventSummary Event, CharacterSummary Character, string Code);
