namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>The contact commands that carry a client request id. An id counts for one action only.</summary>
public enum ContactAction
{
    Add,
    Edit,
    Remove,
    AddFromMessage,
    Link
}
