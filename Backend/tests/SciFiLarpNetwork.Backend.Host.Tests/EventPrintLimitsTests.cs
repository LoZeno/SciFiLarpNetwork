using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.EventPrints;

namespace SciFiLarpNetwork.Backend.Tests.Host;

/// <summary>
/// Each part of an event print goes through its catalog's own print, so the event print limits must fit within every
/// catalog's limits; otherwise a full part would be refused at print time.
/// </summary>
public sealed class EventPrintLimitsTests
{
    [Fact]
    public void PartFitsInOnePrintOfEveryCatalog() =>
        Assert.InRange(EventPrintRules.MaxCardsPerPart, 1,
            Math.Min(IItemPrintService.MaxCards, Math.Min(ISubstancePrintService.MaxCards, IDatapadPrintService.MaxCards)));

    [Fact]
    public void CopiesOfOneEntryFitInOnePrintOfEveryCatalog() =>
        Assert.InRange(EventPrintRules.MaxCopies, 1,
            Math.Min(IItemPrintService.MaxCopiesPerItem,
                Math.Min(ISubstancePrintService.MaxCopiesPerSubstance, IDatapadPrintService.MaxCopiesPerDatapad)));
}
