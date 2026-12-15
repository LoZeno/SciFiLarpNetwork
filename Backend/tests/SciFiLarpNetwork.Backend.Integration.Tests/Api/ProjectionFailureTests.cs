using System.Diagnostics;
using System.Text.Json;
using JasperFx.Events;
using JasperFx.Events.Daemon;
using JasperFx.Events.Projections;
using Marten;
using Marten.Events.Aggregation;
using Marten.Subscriptions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;
using IProjectionCoordinator = Marten.Events.Daemon.Coordination.IProjectionCoordinator;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

[Collection("Api database")]
public sealed class ProjectionFailureTests(ApiApplicationFactory factory) : IClassFixture<ApiApplicationFactory>
{
    private const string ParkedCheck = "ParkedIdentitiesHealthCheck";
    private const string DeadLetterCheck = "projections";
    private const string PausedCheck = "paused-projections";

    private static readonly TimeSpan DaemonTimeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AFailingEventParksItsDocumentAndOtherDocumentsStillApply()
    {
        await using var host = await HostWithProbeProjectionAsync(new ProbeProjection());
        var store = host.Services.GetRequiredService<IDocumentStore>();
        var failingStreamId = await StartParkedStreamAsync(host);
        var healthyStreamId = Guid.NewGuid();

        await AppendAsync(store, session => session.Events.StartStream<ProbeDocument>(healthyStreamId, new ProbeRecovered()));

        Assert.Equal(
            new { Healthy = (ProbeDocument?)new ProbeDocument(healthyStreamId, "recovered"), StillParked = true },
            new
            {
                Healthy = await ProbeDocumentOnceAppliedAsync(store, healthyStreamId),
                StillParked = await IsParkedAsync(host, failingStreamId)
            });
    }

    [Fact]
    public async Task ReadinessIsDegradedAndNamesTheProjectionWithAParkedDocument()
    {
        await using var host = await HostWithProbeProjectionAsync(new ProbeProjection());
        using var client = host.CreateClient();
        await StartParkedStreamAsync(host);

        var (overall, parked, description) = await ReadinessAsync(client, ParkedCheck);

        Assert.Equal(
            new { Overall = "Degraded", Parked = "Degraded", NamesProjection = true },
            new
            {
                Overall = overall,
                Parked = parked,
                NamesProjection = description.Contains(nameof(ProbeDocument), StringComparison.Ordinal)
            });
    }

    [Fact]
    public async Task AWriteThroughFetchForWritingFailsWhileTheDocumentIsParked()
    {
        await using var host = await HostWithProbeProjectionAsync(new ProbeProjection());
        var streamId = await StartParkedStreamAsync(host);

        var error = await Record.ExceptionAsync(() =>
            WriteThroughFetchForWritingAsync(host.Services.GetRequiredService<IDocumentStore>(), streamId));

        Assert.Equal(ProbeProjection.FailureMessage, error?.GetBaseException().Message);
    }

    [Fact]
    public async Task ReplayingAParkedDocumentAfterTheFixAppliesEveryHeldEvent()
    {
        var projection = new ProbeProjection();
        await using var host = await HostWithProbeProjectionAsync(projection);
        var streamId = await StartParkedStreamAsync(host);

        projection.IsFixed = true;
        await MainDaemon(host).ReplayParkedIdentityAsync(nameof(ProbeDocument), null, streamId, Token);

        Assert.Equal(
            new ProbeDocument(streamId, "recovered"),
            await ProbeDocumentOnceAppliedAsync(host.Services.GetRequiredService<IDocumentStore>(), streamId));
    }

    [Fact]
    public async Task ReadinessIsHealthyAgainOnceTheParkedDocumentIsReplayed()
    {
        var projection = new ProbeProjection();
        await using var host = await HostWithProbeProjectionAsync(projection);
        using var client = host.CreateClient();
        var streamId = await StartParkedStreamAsync(host);

        projection.IsFixed = true;
        await MainDaemon(host).ReplayParkedIdentityAsync(nameof(ProbeDocument), null, streamId, Token);

        Assert.Equal("Healthy", await StatusOnceHealthyAsync(client, ParkedCheck));
    }

    [Fact]
    public async Task ReadinessCountsEachDeadLetterAndShowsTheNewestSoANewFailureIsVisible()
    {
        await using var host = await HostWithProbeProjectionAsync(new ProbeProjection());
        using var client = host.CreateClient();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        await DeadLetterAnEventAsync(host);
        // Readiness shows whole seconds, so the two failures must not share one.
        await Task.Delay(TimeSpan.FromSeconds(1.1), Token);
        await DeadLetterAnEventAsync(host);
        await WaitUntilAsync(async () => await ProbeDeadLetterCountAsync(store) == 2, "two probe dead letters");
        var newest = await NewestProbeDeadLetterTimeAsync(store);

        var (_, _, description) = await ReadinessAsync(client, DeadLetterCheck);

        Assert.EndsWith($": ProbeDocument (2 skipped, newest {newest.UtcDateTime:u}).", description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadinessIsHealthyAgainOnceTheProjectionsDeadLettersAreCleared()
    {
        await using var host = await HostWithProbeProjectionAsync(new ProbeProjection());
        using var client = host.CreateClient();
        await DeadLetterAnEventAsync(host);
        await WaitUntilAsync(
            async () => (await ReadinessAsync(client, DeadLetterCheck)).Status == "Degraded",
            "a Degraded projections readiness");

        await ClearDeadLettersAsync(host.Services.GetRequiredService<IDocumentStore>(), nameof(ProbeDocument));

        Assert.Equal("Healthy", await StatusOnceHealthyAsync(client, DeadLetterCheck));
    }

    [Fact]
    public async Task ReadinessNamesAPausedSubscriptionAndItsFailureCategoryButNotTheErrorText()
    {
        await using var host = await HostWithProbeSubscriptionAsync(new ProbeSubscription());
        using var client = host.CreateClient();
        await PauseProbeSubscriptionAsync(host);

        Assert.Equal(
            ("Degraded", "Degraded", "These projections or subscriptions are paused: ProbeSubscription:All (Other)."),
            await ReadinessOnceAsync(client, PausedCheck, "Degraded"));
    }

    [Fact]
    public async Task ReadinessIsHealthyAgainOnceThePausedSubscriptionRuns()
    {
        var subscription = new ProbeSubscription();
        await using var host = await HostWithProbeSubscriptionAsync(subscription);
        using var client = host.CreateClient();
        await PauseProbeSubscriptionAsync(host);
        await ReadinessOnceAsync(client, PausedCheck, "Degraded");

        subscription.IsFixed = true;
        await WaitUntilAsync(() => Task.FromResult(subscription.HasProcessed), "the subscription to process the event");

        Assert.Equal("Healthy", await StatusOnceHealthyAsync(client, PausedCheck));
    }

    private Task<WebApplicationFactory<Program>> HostWithProbeSubscriptionAsync(ProbeSubscription subscription) =>
        factory.HostOnItsOwnDatabaseAsync(services => services.ConfigureMarten(options =>
            options.Events.Subscribe(subscription)));

    private static Task PauseProbeSubscriptionAsync(WebApplicationFactory<Program> host) =>
        AppendAsync(
            host.Services.GetRequiredService<IDocumentStore>(),
            session => session.Events.StartStream(Guid.NewGuid(), new ProbeFailed()));

    /// <summary>Polls, because Marten restarts a paused shard every few seconds and clears its failure as it does.</summary>
    private static async Task<(string Overall, string Status, string Description)> ReadinessOnceAsync(
        HttpClient client,
        string checkName,
        string awaitedStatus)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            var readiness = await ReadinessAsync(client, checkName);
            if (readiness.Status == awaitedStatus || waited.Elapsed > DaemonTimeout)
            {
                return readiness;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), Token);
        }
    }

    private static IProjectionDaemon MainDaemon(WebApplicationFactory<Program> host) =>
        host.Services.GetRequiredService<IProjectionCoordinator>().DaemonForMainDatabase();

    private static async Task<bool> IsParkedAsync(WebApplicationFactory<Program> host, Guid streamId)
    {
        var parked = await MainDaemon(host).FetchParkedIdentitiesAsync(nameof(ProbeDocument), null, Token);
        return parked.Any(identity => identity.IdentityText == streamId.ToString("D"));
    }

    private static async Task<Guid> StartParkedStreamAsync(WebApplicationFactory<Program> host)
    {
        var streamId = Guid.NewGuid();
        await AppendAsync(
            host.Services.GetRequiredService<IDocumentStore>(),
            session => session.Events.StartStream<ProbeDocument>(streamId, new ProbeFailed(), new ProbeRecovered()));
        await WaitUntilAsync(() => IsParkedAsync(host, streamId), "the probe document to be parked");
        return streamId;
    }

    /// <summary>Discarding a parked document dead-letters the event that still fails, as Marten 9 did by itself.</summary>
    private static async Task DeadLetterAnEventAsync(WebApplicationFactory<Program> host)
    {
        var streamId = await StartParkedStreamAsync(host);
        await MainDaemon(host).DiscardParkedIdentityAsync(nameof(ProbeDocument), null, streamId, Token);
    }

    private static async Task<int> ProbeDeadLetterCountAsync(IDocumentStore store)
    {
        await using var session = store.QuerySession();
        return await session.Query<DeadLetterEvent>()
            .CountAsync(deadLetter => deadLetter.ProjectionName == nameof(ProbeDocument), Token);
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, string awaited)
    {
        var waited = Stopwatch.StartNew();
        while (!await condition())
        {
            if (waited.Elapsed > DaemonTimeout)
            {
                throw new TimeoutException($"Gave up waiting for {awaited} after {DaemonTimeout}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), Token);
        }
    }

    private static async Task AppendAsync(IDocumentStore store, Action<IDocumentSession> append)
    {
        await using var session = store.LightweightSession();
        append(session);
        await session.SaveChangesAsync(Token);
    }

    private static async Task WriteThroughFetchForWritingAsync(IDocumentStore store, Guid streamId)
    {
        await using var session = store.LightweightSession();
        var stream = await session.Events.FetchForWriting<ProbeDocument>(streamId, Token);
        stream.AppendOne(new ProbeRecovered());
        await session.SaveChangesAsync(Token);
    }

    private static async Task ClearDeadLettersAsync(IDocumentStore store, string projectionName)
    {
        await using var session = store.LightweightSession();
        session.DeleteWhere<DeadLetterEvent>(deadLetter => deadLetter.ProjectionName == projectionName);
        await session.SaveChangesAsync(Token);
    }

    private static async Task<string> StatusOnceHealthyAsync(HttpClient client, string checkName) =>
        (await ReadinessOnceAsync(client, checkName, "Healthy")).Status;

    private Task<WebApplicationFactory<Program>> HostWithProbeProjectionAsync(ProbeProjection projection) =>
        factory.HostOnItsOwnDatabaseAsync(services => services.ConfigureMarten(options =>
            options.Projections.Add(projection, ProjectionLifecycle.Async)));

    private static async Task<DateTimeOffset> NewestProbeDeadLetterTimeAsync(IDocumentStore store)
    {
        await using var session = store.QuerySession();
        var deadLetters = await session.Query<DeadLetterEvent>()
            .Where(deadLetter => deadLetter.ProjectionName == nameof(ProbeDocument))
            .ToListAsync(Token);
        return deadLetters.Max(deadLetter => deadLetter.Timestamp);
    }

    private static async Task<ProbeDocument?> ProbeDocumentOnceAppliedAsync(IDocumentStore store, Guid streamId)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            await using var session = store.QuerySession();
            var document = await session.LoadAsync<ProbeDocument>(streamId, Token);
            if (document is not null || waited.Elapsed > DaemonTimeout)
            {
                return document;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), Token);
        }
    }

    private static async Task<(string Overall, string Status, string Description)> ReadinessAsync(
        HttpClient client,
        string checkName)
    {
        using var response = await client.GetAsync("/local/health/ready", Token);
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(Token), cancellationToken: Token);
        var check = body.RootElement.GetProperty("checks").GetProperty(checkName);
        return (
            body.RootElement.GetProperty("status").GetString() ?? string.Empty,
            check.GetProperty("status").GetString() ?? string.Empty,
            check.GetProperty("description").GetString() ?? string.Empty);
    }
}

public sealed record ProbeFailed;

public sealed record ProbeRecovered;

public sealed record ProbeDocument(Guid Id, string State);

public sealed class ProbeSubscription : SubscriptionBase
{
    private volatile bool isFixed;
    private volatile bool hasProcessed;

    public bool IsFixed
    {
        set => isFixed = value;
    }

    public bool HasProcessed => hasProcessed;

    public ProbeSubscription()
    {
        Name = nameof(ProbeSubscription);
        IncludeType<ProbeFailed>();
    }

    public override Task<IChangeListener> ProcessEventsAsync(
        EventRange page,
        ISubscriptionController controller,
        IDocumentOperations operations,
        CancellationToken cancellationToken)
    {
        if (!isFixed)
        {
            throw new InvalidOperationException("The probe subscription fails on this event on purpose.");
        }

        hasProcessed = true;
        return Task.FromResult(NullChangeListener.Instance);
    }
}

public partial class ProbeProjection : SingleStreamProjection<ProbeDocument, Guid>
{
    public const string FailureMessage = "The probe projection fails on this event on purpose.";

    private volatile bool isFixed;

    public bool IsFixed
    {
        set => isFixed = value;
    }

    public ProbeProjection()
    {
        IncludeType<ProbeFailed>();
        IncludeType<ProbeRecovered>();
    }

    public override ProbeDocument? Evolve(ProbeDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            ProbeFailed when !isFixed => throw new InvalidOperationException(FailureMessage),
            ProbeRecovered => new ProbeDocument(id, "recovered"),
            _ => snapshot
        };
}
