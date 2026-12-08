using SciFiLarpNetwork.Backend.Domain.Messages;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Messages;

public sealed class MessageDeliveryTests
{
    private static readonly Guid DefaultNetwork = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid CorePlanets = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid OuterRim = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid SpiceTrade = Guid.Parse("00000000-0000-0000-0000-000000000004");

    [Fact]
    public void SharedDefaultNetworkDeliversAcrossGroupNetworks() =>
        Assert.Equal(RecipientDelivery.Delivered,
            MessageDelivery.Decide(Networks(DefaultNetwork, CorePlanets), Open(DefaultNetwork, OuterRim)));

    [Fact]
    public void SharedNonDefaultNetworkDelivers() =>
        Assert.Equal(RecipientDelivery.Delivered,
            MessageDelivery.Decide(Networks(CorePlanets, SpiceTrade), Open(OuterRim, SpiceTrade)));

    [Fact]
    public void NoNetworkInCommonIsNotDelivered() =>
        Assert.Equal(RecipientDelivery.NoCommonNetwork, MessageDelivery.Decide(Networks(CorePlanets), Open(OuterRim)));

    [Fact]
    public void CharacterWithoutNetworksIsNotDelivered() =>
        Assert.Equal(RecipientDelivery.NoCommonNetwork, MessageDelivery.Decide(Networks(), Open(OuterRim)));

    [Fact]
    public void UnknownInboxIsNotDelivered() =>
        Assert.Equal(RecipientDelivery.UnknownInbox, MessageDelivery.Decide(Networks(CorePlanets), null));

    [Fact]
    public void ClosedInboxIsNotDelivered() =>
        Assert.Equal(RecipientDelivery.ClosedInbox,
            MessageDelivery.Decide(Networks(CorePlanets), new DeliveryTarget(false, false, Networks(CorePlanets))));

    [Fact]
    public void InboxOfAnArchivedCharacterIsNotDelivered() =>
        Assert.Equal(RecipientDelivery.ArchivedCharacter,
            MessageDelivery.Decide(Networks(CorePlanets), new DeliveryTarget(true, true, Networks(CorePlanets))));

    private static DeliveryTarget Open(params Guid[] networks) => new(true, false, Networks(networks));

    private static HashSet<Guid> Networks(params Guid[] networks) => [.. networks];
}
