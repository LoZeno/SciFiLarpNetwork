using System.Diagnostics;
using System.Text.Json;
using JasperFx.Events;
using JasperFx.Events.Daemon;
using JasperFx.Events.Projections;
using Marten;
using Marten.Events.Aggregation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

[Collection("Api database")]
public sealed class ProjectionFailureTests(ApiApplicationFactory factory) : IClassFixture<ApiApplicationFactory>
{
    private static readonly TimeSpan DaemonTimeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AFailingEventIsSkippedAndLaterEventsStillApply()
    {
        await using var host = await HostWithProbeProjectionAsync();
        var streamId = await AppendFailingThenRecoveringEventsAsync(host);

        Assert.Equal(
            new ProbeDocument(streamId, "recovered"),
            await ProbeDocumentOnceAppliedAsync(host.Services.GetRequiredService<IDocumentStore>(), streamId));
    }

    [Fact]
    public async Task ReadinessIsDegradedAndNamesTheProjectionThatSkippedAnEvent()
    {
        await using var host = await HostWithProbeProjectionAsync();
        using var client = host.CreateClient();
        await AppendFailingThenRecoveringEventsAsync(host);

        Assert.Equal(
            new { Overall = "Degraded", Projections = "Degraded", NamesProjection = true },
            await ReadinessOncePastHealthyAsync(client));
    }

    [Fact]
    public async Task ReadinessCountsEachSkippedEventAndShowsTheNewestSoANewFailureIsVisible()
    {
        await using var host = await HostWithProbeProjectionAsync();
        using var client = host.CreateClient();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        await AppendFailingThenRecoveringEventsAsync(host);
        await WaitUntilAsync(() => ProbeDeadLetterExistsAsync(store), "the first probe dead letter");
        // Readiness shows whole seconds, so the two failures must not share one.
        await Task.Delay(TimeSpan.FromSeconds(1.1), Token);
        await AppendFailingThenRecoveringEventsAsync(host);
        await WaitUntilAsync(async () => await ProbeDeadLetterCountAsync(store) == 2, "two probe dead letters");

        var newest = await NewestProbeDeadLetterTimeAsync(store);

        var (_, _, description) = await ReadinessAsync(client);

        Assert.EndsWith($": ProbeDocument (2 skipped, newest {newest.UtcDateTime:u}).", description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadinessIsHealthyAgainOnceTheProjectionsDeadLettersAreCleared()
    {
        await using var host = await HostWithProbeProjectionAsync();
        using var client = host.CreateClient();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        await AppendFailingThenRecoveringEventsAsync(host);
        await WaitUntilAsync(() => ProbeDeadLetterExistsAsync(store), "the probe projection's dead letter");
        await WaitUntilAsync(
            async () => (await ReadinessAsync(client)).Projections == "Degraded",
            "a Degraded projections readiness");

        await ClearDeadLettersAsync(store, nameof(ProbeDocument));

        Assert.Equal("Healthy", await ProjectionsReadinessOnceHealthyAsync(client));
    }

    [Fact]
    public async Task AWriteThroughFetchForWritingFailsOnceTheProjectionSkippedAnEvent()
    {
        await using var host = await HostWithProbeProjectionAsync();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        var streamId = Guid.NewGuid();
        await AppendAsync(store, session => session.Events.StartStream<ProbeDocument>(streamId, new ProbeRecovered()));
        await AppendAsync(store, session => session.Events.Append(streamId, new ProbeFailed()));
        await WaitUntilAsync(() => ProbeDeadLetterExistsAsync(store), "the probe projection's dead letter");
        await WaitUntilAsync(
            async () => await ProbeDocumentOnceAppliedAsync(store, streamId) is not null,
            "the probe projection's snapshot");

        var error = await Record.ExceptionAsync(() => WriteThroughFetchForWritingAsync(store, streamId));

        Assert.Equal(ProbeProjection.FailureMessage, error?.GetBaseException().Message);
    }

    private static async Task<bool> ProbeDeadLetterExistsAsync(IDocumentStore store) =>
        await ProbeDeadLetterCountAsync(store) > 0;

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

    private static async Task<string> ProjectionsReadinessOnceHealthyAsync(HttpClient client)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            var (_, projections, _) = await ReadinessAsync(client);
            if (projections == "Healthy" || waited.Elapsed > DaemonTimeout)
            {
                return projections;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), Token);
        }
    }

    private Task<WebApplicationFactory<Program>> HostWithProbeProjectionAsync() =>
        factory.HostOnItsOwnDatabaseAsync(services => services.ConfigureMarten(options =>
            options.Projections.Add<ProbeProjection>(ProjectionLifecycle.Async)));

    private static async Task<DateTimeOffset> NewestProbeDeadLetterTimeAsync(IDocumentStore store)
    {
        await using var session = store.QuerySession();
        var deadLetters = await session.Query<DeadLetterEvent>()
            .Where(deadLetter => deadLetter.ProjectionName == nameof(ProbeDocument))
            .ToListAsync(Token);
        return deadLetters.Max(deadLetter => deadLetter.Timestamp);
    }

    private static async Task<Guid> AppendFailingThenRecoveringEventsAsync(WebApplicationFactory<Program> host)
    {
        var streamId = Guid.NewGuid();
        await using var session = host.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.StartStream<ProbeDocument>(streamId, new ProbeFailed(), new ProbeRecovered());
        await session.SaveChangesAsync(Token);
        return streamId;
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

    private static async Task<object> ReadinessOncePastHealthyAsync(HttpClient client)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            var (overall, projections, description) = await ReadinessAsync(client);
            if (projections != "Healthy" || waited.Elapsed > DaemonTimeout)
            {
                return new
                {
                    Overall = overall,
                    Projections = projections,
                    NamesProjection = description.Contains(nameof(ProbeDocument), StringComparison.Ordinal)
                };
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), Token);
        }
    }

    private static async Task<(string Overall, string Projections, string Description)> ReadinessAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/local/health/ready", Token);
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(Token), cancellationToken: Token);
        var check = body.RootElement.GetProperty("checks").GetProperty("projections");
        return (
            body.RootElement.GetProperty("status").GetString() ?? string.Empty,
            check.GetProperty("status").GetString() ?? string.Empty,
            check.GetProperty("description").GetString() ?? string.Empty);
    }
}

public sealed record ProbeFailed;

public sealed record ProbeRecovered;

public sealed record ProbeDocument(Guid Id, string State);

public partial class ProbeProjection : SingleStreamProjection<ProbeDocument, Guid>
{
    public const string FailureMessage = "The probe projection fails on this event on purpose.";

    public ProbeProjection()
    {
        IncludeType<ProbeFailed>();
        IncludeType<ProbeRecovered>();
    }

    public override ProbeDocument? Evolve(ProbeDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            ProbeFailed => throw new InvalidOperationException(FailureMessage),
            ProbeRecovered => new ProbeDocument(id, "recovered"),
            _ => snapshot
        };
}
