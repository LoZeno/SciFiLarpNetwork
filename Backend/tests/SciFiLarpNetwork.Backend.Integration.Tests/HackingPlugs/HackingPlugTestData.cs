using JasperFx;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

/// <summary>Makes plugs, and uses them as the start of a hacking challenge does.</summary>
internal sealed class HackingPlugTestData(AdministratorAuthenticationFactory factory)
{
    public static readonly PlugDefinition Spike = new("Spike", PlugPower.Guarantee(5), PlugUsageMode.Limited, 3);

    public IHackingPlugService Plugs => factory.Services.GetRequiredService<IHackingPlugService>();

    public IHackingPlugHistory History => factory.Services.GetRequiredService<IHackingPlugHistory>();

    public IHackingPlugUses Uses => factory.Services.GetRequiredService<IHackingPlugUses>();

    public IDocumentStore Store => factory.Services.GetRequiredService<IDocumentStore>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static PlugChallenge Challenge(int difficulty = 5, int? hackingLevel = 2,
        HackingTarget target = HackingTarget.Datapad, Guid? characterId = null) =>
        new(Guid.NewGuid(), characterId ?? Guid.NewGuid(), hackingLevel, target, difficulty);

    public IDocumentSession OpenSession() => Store.LightweightSession();

    public async Task<PlugWithCode> CreateAsync(PlugDefinition? definition = null) =>
        (await Plugs.CreatePlugAsync(Guid.NewGuid(), definition ?? Spike, Token)).Value!;

    public async Task<int?> RemainingUsesAsync(Guid plugId) => (await Plugs.GetPlugAsync(plugId, Token))!.RemainingUses;

    /// <summary>Applies the plug and saves its use, starting again in a new session when another use got in between.</summary>
    public async Task<PlugApplication> UseAsync(string? code, PlugChallenge? challenge = null)
    {
        while (true)
        {
            await using var session = OpenSession();
            var application = await Uses.ApplyAsync(session, code, challenge ?? Challenge(), Token);
            try
            {
                await session.SaveChangesAsync(Token);
                return application;
            }
            catch (ConcurrencyException)
            {
            }
        }
    }

    /// <summary>Stands for the event of a challenge that starts: any other event, saved in the same session as the use.</summary>
    public static void StartChallenge(IDocumentSession session, Guid challengeId, string uniqueName) =>
        session.Events.StartStream<ConditionDocument>(challengeId,
            new ConditionCreated(challengeId, uniqueName, uniqueName, "Stands for a challenge", DateTimeOffset.UtcNow));
}
