using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

/// <summary>Registration code text: 8 characters in two groups of four.</summary>
internal static class RegistrationCodeText
{
    public static GroupedCodeText Text { get; } = new(8);
}
