namespace SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

/// <summary>Why a character may not sign in to a network, in the order the reasons are checked.</summary>
public enum SignInRefusal
{
    NotRecognised,
    NotActive,
    NotRegisteredToday,
    NetworkNotAllowed
}
