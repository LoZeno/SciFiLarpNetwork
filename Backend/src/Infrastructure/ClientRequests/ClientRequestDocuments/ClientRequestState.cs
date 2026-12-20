namespace SciFiLarpNetwork.Backend.Infrastructure.ClientRequests.ClientRequestDocuments;

public enum ClientRequestState
{
    Succeeded,

    /// <summary>The client closed the id before its request succeeded; a late copy is refused.</summary>
    Cancelled
}
