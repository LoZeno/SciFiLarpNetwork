namespace SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;

/// <summary>What all defenders have found about a hacker's game day in a network.</summary>
/// <param name="Id">See <c>BreachAlertIds.HackerDay</c>.</param>
public sealed record HackerDayFindingsDocument(Guid Id)
{
    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }

    /// <summary>In the order they were found.</summary>
    public FoundThing[] Things { get; init; } = [];

    public FoundOrigin[] Origins { get; init; } = [];
}
