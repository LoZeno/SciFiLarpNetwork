using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.LarpEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Integration.EventPrints;

/// <summary>Creates events, catalog subjects and print lists through the public services.</summary>
internal sealed class EventPrintTestData(AdministratorAuthenticationFactory factory)
{
    public LarpEventTestData Events { get; } = new(factory);

    public ItemTestData Items { get; } = new(factory);

    public SubstanceTestData Substances { get; } = new(factory);

    public DatapadTestData Datapads { get; } = new(factory);

    public IEventPrintListService PrintLists => factory.Services.GetRequiredService<IEventPrintListService>();

    public IEventPrintPartService Parts => factory.Services.GetRequiredService<IEventPrintPartService>();

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task<LarpEventSummary> EventAsync(string name = "Fort weekend") => await Events.CreateEventAsync(name);

    public async Task<Guid> ItemAsync(string name = "Medkit") => (await Items.ItemAsync(name)).ItemId;

    public async Task<EventPrintListSummary> SetAsync(LarpEventSummary larpEvent, CopySubjectKind kind, Guid subjectId,
        int copies) =>
        (await PrintLists.SetEntryAsync(larpEvent.EventId, kind, subjectId, copies, Token)).Value!;

    public async Task<EventPrintListSummary> PrintListAsync(LarpEventSummary larpEvent) =>
        (await PrintLists.GetPrintListAsync(larpEvent.EventId, Token))!;

    public async Task<string> FingerprintAsync(LarpEventSummary larpEvent, EventPrintGroup group) =>
        GroupOf(await PrintListAsync(larpEvent), group).Fingerprint;

    public static EventPrintGroupSummary GroupOf(EventPrintListSummary list, EventPrintGroup group) =>
        list.Groups.Single(summary => summary.Group == group);
}
