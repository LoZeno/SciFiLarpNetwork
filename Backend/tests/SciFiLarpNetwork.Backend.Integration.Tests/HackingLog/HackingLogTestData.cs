using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Administration.AdministratorDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingLog.HackingLogDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.LarpEvents;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;

/// <summary>Reads the hacking log, and stores entries that no feature writes yet.</summary>
internal sealed class HackingLogTestData(AdministratorAuthenticationFactory factory)
{
    private long _sequence = 1_000_000;

    public LarpEventTestData Events { get; } = new(factory);

    public IDocumentStore Store => factory.Services.GetRequiredService<IDocumentStore>();

    private IHackingLogService Log => factory.Services.GetRequiredService<IHackingLogService>();

    private IGameDayClock GameDays => factory.Services.GetRequiredService<IGameDayClock>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The first game day is that of <see cref="LarpEventTestData.FirstDay"/>.</summary>
    public static DateOnly Day(int index) => LarpEventTestData.FirstDay.AddDays(index);

    public DateTimeOffset StartOf(int dayIndex) => GameDays.SpanOf(Day(dayIndex)).StartsAtUtc;

    public void SetNoonOf(int dayIndex) => factory.Clock.SetLocalNow(Day(dayIndex).ToDateTime(new TimeOnly(12, 0)));

    public Task<HackingLogPage> PageAsync(HackingLogQuery query) => Log.GetEntriesAsync(query, Token);

    public async Task<IReadOnlyList<HackingLogEntry>> EntriesAsync() =>
        (await PageAsync(new HackingLogQuery(AllEvents: true))).Entries;

    /// <returns>The target names of the matching entries, in the order they are listed.</returns>
    public async Task<string[]> TargetsAsync(HackingLogQuery query) =>
        [.. (await PageAsync(query)).Entries.Select(entry => entry.TargetName)];

    public async Task<LarpEventSummary> EventOnAsync(string name, params int[] dayIndexes)
    {
        var larpEvent = await Events.CreateEventAsync(name);
        foreach (var index in dayIndexes)
        {
            larpEvent = (await Events.Days.AddDayAsync(larpEvent.EventId, Day(index), null, Token)).Value!;
        }

        return larpEvent;
    }

    public HackingLogEntryDocument Entry(string targetName, DateTimeOffset? at = null) =>
        new(Guid.NewGuid(), _sequence++, at ?? StartOf(0), HackingLogEntryKind.ChallengeStarted, HackingTarget.Network,
            Guid.NewGuid(), targetName, CatalogNames.Normalize(targetName));

    public async Task StoreAsync(params HackingLogEntryDocument[] entries)
    {
        await using var session = Store.LightweightSession();
        session.Store(entries);
        await session.SaveChangesAsync(Token);
    }

    public async Task<AdministratorAccountDocument> AdministratorAsync()
    {
        await factory.BootstrapAdministratorAsync();
        await using var query = Store.QuerySession();
        return await query.Query<AdministratorAccountDocument>().FirstAsync(Token);
    }

    /// <summary>
    /// Checks that no stored entry holds any of <paramref name="secrets"/>, written with or without dashes: codes, message
    /// titles, and the bodies of messages, files and stories.
    /// </summary>
    public async Task AssertHoldsNoneOfAsync(params string[] secrets)
    {
        await using var query = Store.QuerySession();
        var entries = await query.Query<HackingLogEntryDocument>().ToListAsync(Token);
        Assert.NotEmpty(entries);
        var stored = JsonSerializer.Serialize(entries);
        Assert.DoesNotContain(secrets, secret =>
            stored.Contains(secret, StringComparison.OrdinalIgnoreCase)
            || stored.Contains(secret.Replace("-", ""), StringComparison.OrdinalIgnoreCase));
    }
}
