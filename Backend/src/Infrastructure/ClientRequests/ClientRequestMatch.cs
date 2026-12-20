namespace SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;

/// <summary>What the server already knows about a client request id.</summary>
internal enum ClientRequestMatch
{
    New,
    Repeated,
    DifferentContent,
    Cancelled
}
